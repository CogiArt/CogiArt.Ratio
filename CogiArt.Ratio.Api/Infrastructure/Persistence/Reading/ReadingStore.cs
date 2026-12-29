// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth.Accounts;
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
    public async Task<MemoryLongTurnSwitch?> LongTurnSwitchAsync(int ownerId, CancellationToken cancellationToken)
    {
        var row = await db.Set<MemoryLongTurnSwitch>().AsNoTracking().SingleOrDefaultAsync(entry => entry.OwnerId == ownerId, cancellationToken);
        return row is not null && IsOfOwner(row, await OwnerCreatedAsync(ownerId, cancellationToken)) ? row : null;
    }

    public async Task<IReadOnlyList<int>> LongTurnOwnersAsync(CancellationToken cancellationToken)
    {
        var switched = await db.Set<MemoryLongTurnSwitch>().Where(row => row.LongTurnsSinceUtc != null).Select(row => row.OwnerId)
            .ToListAsync(cancellationToken);
        var owners = new List<int>();
        foreach (var ownerId in switched)
        {
            if (await LongTurnSwitchAsync(ownerId, cancellationToken) is not null)
            {
                owners.Add(ownerId);
            }
        }

        return owners;
    }

    public Task SetLongTurnSwitchAsync(int ownerId, bool enabled, CancellationToken cancellationToken) =>
        LockedAsync(ownerId, async () =>
        {
            await DeleteGuessesOfEarlierOwnerAsync(ownerId, cancellationToken);
            var created = await OwnerCreatedAsync(ownerId, cancellationToken);
            var row = await db.Set<MemoryLongTurnSwitch>().SingleOrDefaultAsync(entry => entry.OwnerId == ownerId, cancellationToken);
            if (row is null)
            {
                row = new MemoryLongTurnSwitch { OwnerId = ownerId };
                db.Add(row);
            }
            else
            {
                await db.Entry(row).ReloadAsync(cancellationToken);
            }

            if (enabled)
            {
                row.LongTurnsSinceUtc = IsOfOwner(row, created) ? row.LongTurnsSinceUtc ?? Now() : Now();
                row.OwnerCreatedUtc = created;
            }
            else
            {
                row.LongTurnsSinceUtc = null;
            }

            await db.SaveChangesAsync(cancellationToken);
        }, cancellationToken);

    public async Task<MemoryReading?> LastReadingAsync(int ownerId, CancellationToken cancellationToken) =>
        await (await ReadingsOfOwnerAsync(ownerId, cancellationToken))
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<MemoryReading?> LastSentReadingAsync(int ownerId, CancellationToken cancellationToken) =>
        await (await ReadingsOfOwnerAsync(ownerId, cancellationToken))
            .FirstOrDefaultAsync(reading => reading.Calls > 0, cancellationToken);

    public async Task<MemoryReading?> LastCompletedReadingAsync(int ownerId, CancellationToken cancellationToken) =>
        await (await ReadingsOfOwnerAsync(ownerId, cancellationToken))
            .FirstOrDefaultAsync(reading => reading.Outcome == ReadingOutcome.Completed, cancellationToken);

    public Task SaveReadingAsync(MemoryReading reading, CancellationToken cancellationToken) =>
        LockedAsync(reading.OwnerId, () => WriteReadingAsync(reading, cancellationToken), cancellationToken);

    public Task SettleInterruptedAsync(CancellationToken cancellationToken) =>
        db.Set<MemoryReading>()
            .Where(reading => reading.Outcome == ReadingOutcome.Running)
            .ExecuteUpdateAsync(set => set.SetProperty(reading => reading.Outcome, ReadingOutcome.Interrupted), cancellationToken);

    public async Task<IReadOnlyList<MemoryGuess>> GuessesAsync(int ownerId, CancellationToken cancellationToken) =>
        await OfEarlierOwnerAsync(ownerId, cancellationToken) ? [] : await db.Set<MemoryGuess>().AsNoTracking()
            .Where(guess => guess.OwnerId == ownerId)
            .OrderByDescending(guess => guess.FoundUtc).ThenBy(guess => guess.Id)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<MemoryGuessEvidence>> EvidenceAsync(int ownerId, CancellationToken cancellationToken) =>
        await db.Set<MemoryGuessEvidence>().AsNoTracking()
            .Where(evidence => db.Set<MemoryGuess>().Any(guess => guess.Id == evidence.GuessId && guess.OwnerId == ownerId))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<GuessWithEvidence>> ShownAsync(int ownerId, CancellationToken cancellationToken)
    {
        if (await OfEarlierOwnerAsync(ownerId, cancellationToken))
        {
            return [];
        }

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
            foreach (var proposal in proposals.OrderBy(entry => entry.RunId.ToString(), StringComparer.Ordinal))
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
            await EvidenceRunLock.TakeAsync(db, ownerId, guessId, cancellationToken);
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
        LockedAsync(ownerId, () => DeleteGuessesAsync(ownerId, cancellationToken), cancellationToken);

    public async Task PurgeAsync(DateTime? declinedCutoff, DateTime recordCutoff, CancellationToken cancellationToken)
    {
        if (declinedCutoff is { } cutoff)
        {
            await db.Set<MemoryGuess>()
                .Where(guess => guess.State == GuessState.Declined && guess.DeclinedUtc <= cutoff)
                .ExecuteDeleteAsync(cancellationToken);
        }

        await db.Set<MemoryReading>().Where(reading => reading.StartedUtc <= recordCutoff).ExecuteDeleteAsync(cancellationToken);
        foreach (var ownerId in await db.Set<MemoryLongTurnSwitch>().Select(row => row.OwnerId).ToListAsync(cancellationToken))
        {
            await LockedAsync(ownerId, () => DeleteGuessesOfEarlierOwnerAsync(ownerId, cancellationToken), cancellationToken);
        }
    }

    private async Task ShowWaitingAsync(int ownerId, CancellationToken cancellationToken)
    {
        var row = await db.Set<MemoryLongTurnSwitch>().SingleOrDefaultAsync(entry => entry.OwnerId == ownerId, cancellationToken);
        if (row?.LongTurnsSinceUtc is null || await LongTurnSwitchAsync(ownerId, cancellationToken) is null)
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

    private static bool IsOfOwner(MemoryLongTurnSwitch row, DateTime? ownerCreated) =>
        ownerCreated is not null && row.OwnerCreatedUtc == ownerCreated;

    private Task<DateTime?> OwnerCreatedAsync(int ownerId, CancellationToken cancellationToken) =>
        db.Set<OwnerAccount>().Where(owner => owner.Id == ownerId).Select(owner => (DateTime?)owner.CreatedUtc)
            .SingleOrDefaultAsync(cancellationToken);

    /// <summary>The readings of the present owner row, newest first; those before it neither show nor count.</summary>
    private async Task<IQueryable<MemoryReading>> ReadingsOfOwnerAsync(int ownerId, CancellationToken cancellationToken)
    {
        var created = await OwnerCreatedAsync(ownerId, cancellationToken);
        return db.Set<MemoryReading>().AsNoTracking()
            .Where(reading => reading.OwnerId == ownerId && reading.StartedUtc >= created)
            .OrderByDescending(reading => reading.StartedUtc);
    }

    private async Task<bool> OfEarlierOwnerAsync(int ownerId, CancellationToken cancellationToken)
    {
        var row = await db.Set<MemoryLongTurnSwitch>().AsNoTracking().SingleOrDefaultAsync(entry => entry.OwnerId == ownerId, cancellationToken);
        return row is not null && !IsOfOwner(row, await OwnerCreatedAsync(ownerId, cancellationToken));
    }

    private async Task DeleteGuessesOfEarlierOwnerAsync(int ownerId, CancellationToken cancellationToken)
    {
        if (await OfEarlierOwnerAsync(ownerId, cancellationToken))
        {
            await DeleteGuessesAsync(ownerId, cancellationToken);
        }
    }

    /// <summary>Every guess of the owner, the runs of the evidence locked first; the caller holds the owner lock.</summary>
    private async Task DeleteGuessesAsync(int ownerId, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await EvidenceRunLock.TakeAsync(db, ownerId, null, cancellationToken);
        await db.Set<MemoryGuess>().Where(guess => guess.OwnerId == ownerId).ExecuteDeleteAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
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
