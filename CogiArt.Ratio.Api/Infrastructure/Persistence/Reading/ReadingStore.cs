// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.Reading;
using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Api.Domain.Reading;
using CogiArt.Ratio.Api.Infrastructure.Persistence.Memory;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Ratio.Api.Infrastructure.Persistence.Reading;

/// <summary>
/// The tables of the weekly reading (scoped). Every write runs under the owner's memory lock. Storing locks each evidence run row
/// against deletion until its commit.
/// </summary>
/// <param name="db">Ratio's database context</param>
/// <param name="clock">The time source</param>
/// <param name="locks">Serialises the writing operations of one owner</param>
public sealed class ReadingStore(RatioDbContext db, TimeProvider clock, MemoryOwnerLocks locks) : IReadingStore
{
    public Task<MemoryLongTurnSwitch?> LongTurnSwitchAsync(int ownerId, CancellationToken cancellationToken) =>
        db.Set<MemoryLongTurnSwitch>().AsNoTracking().SingleOrDefaultAsync(row => row.OwnerId == ownerId, cancellationToken);

    public async Task<IReadOnlyList<int>> LongTurnOwnersAsync(CancellationToken cancellationToken) =>
        await db.Set<MemoryLongTurnSwitch>().Where(row => row.LongTurnsSinceUtc != null).Select(row => row.OwnerId).ToListAsync(cancellationToken);

    public Task SetLongTurnSwitchAsync(int ownerId, bool enabled, CancellationToken cancellationToken) =>
        LockedAsync(ownerId, async () =>
        {
            var row = await db.Set<MemoryLongTurnSwitch>().SingleOrDefaultAsync(entry => entry.OwnerId == ownerId, cancellationToken);
            if (row is null)
            {
                row = new MemoryLongTurnSwitch { OwnerId = ownerId };
                db.Add(row);
            }

            row.LongTurnsSinceUtc = enabled ? row.LongTurnsSinceUtc ?? Now() : null;
            await db.SaveChangesAsync(cancellationToken);
        }, cancellationToken);

    public Task<MemoryReading?> LastReadingAsync(int ownerId, CancellationToken cancellationToken) =>
        db.Set<MemoryReading>().AsNoTracking()
            .Where(reading => reading.OwnerId == ownerId)
            .OrderByDescending(reading => reading.StartedUtc)
            .FirstOrDefaultAsync(cancellationToken);

    public Task<MemoryReading?> LastCompletedReadingAsync(int ownerId, CancellationToken cancellationToken) =>
        db.Set<MemoryReading>().AsNoTracking()
            .Where(reading => reading.OwnerId == ownerId && reading.Outcome == ReadingOutcome.Completed)
            .OrderByDescending(reading => reading.StartedUtc)
            .FirstOrDefaultAsync(cancellationToken);

    public Task SaveReadingAsync(MemoryReading reading, CancellationToken cancellationToken) =>
        LockedAsync(reading.OwnerId, () => WriteReadingAsync(reading, cancellationToken), cancellationToken);

    public Task SettleInterruptedAsync(CancellationToken cancellationToken) =>
        db.Set<MemoryReading>()
            .Where(reading => reading.Outcome == ReadingOutcome.Running)
            .ExecuteUpdateAsync(set => set.SetProperty(reading => reading.Outcome, ReadingOutcome.Interrupted), cancellationToken);

    public async Task<IReadOnlyList<MemoryGuess>> GuessesAsync(int ownerId, CancellationToken cancellationToken) =>
        await db.Set<MemoryGuess>().AsNoTracking()
            .Where(guess => guess.OwnerId == ownerId)
            .OrderByDescending(guess => guess.FoundUtc).ThenBy(guess => guess.Id)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<GuessWithEvidence>> ShownAsync(int ownerId, CancellationToken cancellationToken)
    {
        var rows = await db.Set<MemoryGuess>().AsNoTracking()
            .Where(guess => guess.OwnerId == ownerId && guess.State == GuessState.Waiting && guess.ShownUtc != null)
            .Join(db.Set<MemoryGuessEvidence>().AsNoTracking(), guess => guess.Id, evidence => evidence.GuessId,
                (guess, evidence) => new { guess, evidence })
            .ToListAsync(cancellationToken);
        return rows
            .OrderBy(row => row.guess.ShownUtc).ThenBy(row => row.guess.FoundUtc).ThenBy(row => row.guess.Id)
            .Select(row => new GuessWithEvidence(row.guess, row.evidence))
            .ToList();
    }

    public Task<bool> StoreAsync(
        MemoryReading reading, DateTime since, IReadOnlyList<GuessProposal> proposals, CancellationToken cancellationToken) =>
        locks.RunAsync(reading.OwnerId, async () =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
            var switched = await LongTurnSwitchAsync(reading.OwnerId, cancellationToken);
            if (switched?.LongTurnsSinceUtc != since)
            {
                return false;
            }

            var now = Now();
            foreach (var proposal in proposals)
            {
                var held = await db.Database
                    .SqlQuery<Guid>($"SELECT id AS \"Value\" FROM conversation_runs WHERE id = {proposal.RunId} FOR KEY SHARE")
                    .ToListAsync(cancellationToken);
                if (held.Count == 0)
                {
                    reading.EvidenceGone++;
                    continue;
                }

                var guess = new MemoryGuess
                {
                    Id = Guid.NewGuid(),
                    OwnerId = reading.OwnerId,
                    Kind = GuessKind.LongTurn,
                    Matter = proposal.Matter,
                    Turn = proposal.Turn,
                    State = GuessState.Waiting,
                    FoundUtc = now,
                };
                db.Add(guess);
                db.Add(new MemoryGuessEvidence { GuessId = guess.Id, RunId = proposal.RunId, ConversationId = proposal.ConversationId });
                reading.Stored++;
            }

            await db.SaveChangesAsync(cancellationToken);
            await ShowWaitingAsync(reading.OwnerId, cancellationToken);
            await WriteReadingAsync(reading, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return true;
        }, cancellationToken);

    public Task ReleaseAsync(int ownerId, CancellationToken cancellationToken) =>
        LockedAsync(ownerId, () => ShowWaitingAsync(ownerId, cancellationToken), cancellationToken);

    public Task<bool> DeclineGuessAsync(int ownerId, Guid guessId, CancellationToken cancellationToken) =>
        locks.RunAsync(ownerId, async () =>
        {
            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
            var now = Now();
            var declined = await db.Set<MemoryGuess>()
                .Where(guess => guess.Id == guessId && guess.OwnerId == ownerId && guess.State == GuessState.Waiting && guess.ShownUtc != null)
                .ExecuteUpdateAsync(
                    set => set.SetProperty(guess => guess.State, GuessState.Declined).SetProperty(guess => guess.DeclinedUtc, (DateTime?)now),
                    cancellationToken);
            if (declined == 0)
            {
                return false;
            }

            await db.Set<MemoryGuessEvidence>().Where(evidence => evidence.GuessId == guessId).ExecuteDeleteAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return true;
        }, cancellationToken);

    public Task DeleteAllAsync(int ownerId, CancellationToken cancellationToken) =>
        LockedAsync(
            ownerId,
            () => db.Set<MemoryGuess>().Where(guess => guess.OwnerId == ownerId).ExecuteDeleteAsync(cancellationToken),
            cancellationToken);

    public async Task PurgeAsync(DateTime? declinedCutoff, DateTime recordCutoff, CancellationToken cancellationToken)
    {
        if (declinedCutoff is { } cutoff)
        {
            await db.Set<MemoryGuess>()
                .Where(guess => guess.State == GuessState.Declined && guess.DeclinedUtc <= cutoff)
                .ExecuteDeleteAsync(cancellationToken);
        }

        await db.Set<MemoryReading>().Where(reading => reading.StartedUtc <= recordCutoff).ExecuteDeleteAsync(cancellationToken);
    }

    private async Task ShowWaitingAsync(int ownerId, CancellationToken cancellationToken)
    {
        var row = await db.Set<MemoryLongTurnSwitch>().SingleOrDefaultAsync(entry => entry.OwnerId == ownerId, cancellationToken);
        if (row?.LongTurnsSinceUtc is null)
        {
            return;
        }

        await db.Entry(row).ReloadAsync(cancellationToken);
        var now = Now();
        var recent = row.ReleasedUtc.Where(released => released > now.AddDays(-ReadingLimits.ShownPeriodDays)).ToList();
        var next = await db.Set<MemoryGuess>()
            .Where(guess => guess.OwnerId == ownerId && guess.State == GuessState.Waiting && guess.ShownUtc == null)
            .OrderBy(guess => guess.FoundUtc).ThenBy(guess => guess.Id)
            .Take(Math.Max(0, ReadingLimits.ShownPerPeriod - recent.Count))
            .ToListAsync(cancellationToken);
        if (next.Count == 0)
        {
            return;
        }

        foreach (var guess in next)
        {
            guess.ShownUtc = now;
            recent.Add(now);
        }

        row.ReleasedUtc = recent;
        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task WriteReadingAsync(MemoryReading reading, CancellationToken cancellationToken)
    {
        var known = await db.Set<MemoryReading>().AsNoTracking().AnyAsync(row => row.Id == reading.Id, cancellationToken);
        db.ChangeTracker.Clear();
        db.Entry(reading).State = known ? EntityState.Modified : EntityState.Added;
        await db.SaveChangesAsync(cancellationToken);
    }

    private Task LockedAsync(int ownerId, Func<Task> body, CancellationToken cancellationToken) =>
        locks.RunAsync(ownerId, async () =>
        {
            await body();
            return true;
        }, cancellationToken);

    private DateTime Now() => clock.GetUtcNow().UtcDateTime;
}
