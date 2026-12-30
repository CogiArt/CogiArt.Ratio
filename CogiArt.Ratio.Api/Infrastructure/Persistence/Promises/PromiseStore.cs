// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth.Accounts;
using CogiArt.Ratio.Api.Application.Memory;
using CogiArt.Ratio.Api.Application.Promises;
using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Api.Domain.Promises;
using CogiArt.Ratio.Api.Infrastructure.Persistence.Memory;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Ratio.Api.Infrastructure.Persistence.Promises;

/// <summary>
/// The tables of the promises (scoped). Every write runs under the owner's memory lock; a write about a run locks the run row against
/// deletion until its commit. Rows of an earlier owner neither show nor count and are removed.
/// </summary>
/// <param name="db">Ratio's database context</param>
/// <param name="clock">The time source</param>
/// <param name="locks">Serialises the writing operations of one owner</param>
public sealed class PromiseStore(RatioDbContext db, TimeProvider clock, MemoryOwnerLocks locks) : IPromiseStore
{
    public async Task<PromiseSwitch?> SwitchAsync(int ownerId, CancellationToken cancellationToken)
    {
        var row = await db.Set<PromiseSwitch>().AsNoTracking().SingleOrDefaultAsync(entry => entry.OwnerId == ownerId, cancellationToken);
        return row is not null && IsOfOwner(row, await OwnerCreatedAsync(ownerId, cancellationToken)) ? row : null;
    }

    public async Task<IReadOnlyList<int>> OwnersAsync(CancellationToken cancellationToken)
    {
        var switched = await db.Set<PromiseSwitch>().Where(row => row.SinceUtc != null).Select(row => row.OwnerId)
            .ToListAsync(cancellationToken);
        var owners = new List<int>();
        foreach (var ownerId in switched)
        {
            if (await SwitchAsync(ownerId, cancellationToken) is not null)
            {
                owners.Add(ownerId);
            }
        }

        return owners;
    }

    public Task SetSwitchAsync(int ownerId, bool enabled, CancellationToken cancellationToken) =>
        locks.RunAsync(ownerId, async () =>
        {
            await DeleteOfEarlierOwnerAsync(ownerId, cancellationToken);
            var row = await db.Set<PromiseSwitch>().SingleOrDefaultAsync(entry => entry.OwnerId == ownerId, cancellationToken);
            if (row is null)
            {
                row = new PromiseSwitch { OwnerId = ownerId };
                db.Add(row);
            }
            else
            {
                await db.Entry(row).ReloadAsync(cancellationToken);
            }

            if (!enabled)
            {
                row.SinceUtc = null;
                row.LastLeft = 0;
                row.OfferSinceUtc = null;
            }
            else
            {
                if (row.StoppedByCounterUtc is not null)
                {
                    row.CounterSinceUtc = Now();
                    row.StoppedByCounterUtc = null;
                }

                row.SinceUtc ??= Now();
                row.OwnerCreatedUtc = await OwnerCreatedAsync(ownerId, cancellationToken);
            }

            await db.SaveChangesAsync(cancellationToken);
            return true;
        }, cancellationToken);

    public async Task<IReadOnlyList<Promise>> PromisesAsync(int ownerId, CancellationToken cancellationToken) =>
        await SwitchAsync(ownerId, cancellationToken) is null
            ? []
            : await db.Set<Promise>().AsNoTracking().Where(line => line.OwnerId == ownerId).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<PromiseMessage>> MessagesAsync(int ownerId, CancellationToken cancellationToken) =>
        await db.Set<PromiseMessage>().AsNoTracking().Where(mark => mark.OwnerId == ownerId).ToListAsync(cancellationToken);

    public Task<bool> BeginTryAsync(
        int ownerId, DateTime since, Guid runId, bool firstOfRound, int waiting, CancellationToken cancellationToken) =>
        OfRunAsync(ownerId, since, runId, async row =>
        {
            var mark = await db.Set<PromiseMessage>().SingleOrDefaultAsync(entry => entry.RunId == runId, cancellationToken);
            if (mark is null)
            {
                mark = new PromiseMessage { RunId = runId, OwnerId = ownerId };
                db.Add(mark);
            }

            mark.Tries++;
            mark.LastTriedUtc = Now();
            if (firstOfRound)
            {
                row.LastRoundUtc = Now();
                row.LastNotKept = 0;
                row.LastUnanswered = 0;
            }

            row.LastLeft = waiting - 1;
        }, cancellationToken);

    public Task<bool> StoreAsync(
        int ownerId, DateTime since, Guid runId, IReadOnlyList<Promise> lines, int notKept, bool guardAnswered,
        CancellationToken cancellationToken) =>
        OfRunAsync(ownerId, since, runId, async row =>
        {
            var open = await db.Set<Promise>().AsNoTracking()
                .Where(line => line.OwnerId == ownerId && line.End == null)
                .Select(line => new { line.Matter, line.DueOn })
                .ToListAsync(cancellationToken);
            var known = open.Select(line => (MemoryQuote.DuplicateKey(line.Matter!), line.DueOn)).ToHashSet();
            db.AddRange(lines.Where(line => known.Add((MemoryQuote.DuplicateKey(line.Matter!), line.DueOn))));
            var mark = await db.Set<PromiseMessage>().SingleAsync(entry => entry.RunId == runId, cancellationToken);
            mark.Read = true;
            row.LastNotKept += notKept;
            row.LastUnanswered += guardAnswered ? 0 : 1;
        }, cancellationToken);

    public Task<bool> MarkUnansweredAsync(int ownerId, DateTime since, Guid runId, CancellationToken cancellationToken) =>
        OfRunAsync(ownerId, since, runId, row =>
        {
            row.LastUnanswered++;
            return Task.CompletedTask;
        }, cancellationToken);

    public Task<PromiseOutcome> DecideAsync(
        int ownerId, Guid promiseId, PromiseDecision decision, CancellationToken cancellationToken) =>
        locks.RunAsync(ownerId, async () =>
        {
            if (await SwitchAsync(ownerId, cancellationToken) is null)
            {
                return PromiseOutcome.NotFound;
            }

            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
            var one = db.Set<Promise>().Where(line => line.Id == promiseId && line.OwnerId == ownerId);
            if (await ApplyAsync(one, decision, cancellationToken) == 0)
            {
                return PromiseOutcome.NotFound;
            }

            var halted = decision == PromiseDecision.NoPromise && await HaltAsync(ownerId, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return halted ? PromiseOutcome.Halted : PromiseOutcome.Decided;
        }, cancellationToken);

    public Task<bool> SetOfferSwitchAsync(int ownerId, bool enabled, CancellationToken cancellationToken) =>
        locks.RunAsync(ownerId, async () =>
        {
            var row = await RowOfOwnerAsync(ownerId, cancellationToken);
            if (enabled && row?.SinceUtc is null)
            {
                return false;
            }

            if (row is null)
            {
                return true;
            }

            if (!enabled)
            {
                row.OfferSinceUtc = null;
            }
            else
            {
                if (row.OfferStoppedByCounterUtc is not null)
                {
                    row.OfferCounterSinceUtc = Now();
                    row.OfferStoppedByCounterUtc = null;
                }

                row.OfferSinceUtc ??= Now();
            }

            await db.SaveChangesAsync(cancellationToken);
            return true;
        }, cancellationToken);

    public Task<bool> NoteOfferAsync(int ownerId, Guid promiseId, CancellationToken cancellationToken) =>
        locks.RunAsync(ownerId, async () =>
        {
            var row = await RowOfOwnerAsync(ownerId, cancellationToken);
            var today = StartOfToday();
            if (row?.OfferSinceUtc is null)
            {
                return false;
            }

            // Two windows that ask at once choose the same line: the second one gets today's line too, and nothing is written again.
            if (row.LastOfferUtc >= today)
            {
                return row.LastOfferPromiseId == promiseId;
            }

            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
            DateTime? now = Now();
            var noted = await db.Set<Promise>()
                .Where(line => line.Id == promiseId && line.OwnerId == ownerId && line.End == null && line.OfferedUtc == null)
                .ExecuteUpdateAsync(set => set.SetProperty(line => line.OfferedUtc, now), cancellationToken);
            if (noted == 0)
            {
                return false;
            }

            row.LastOfferUtc = now;
            row.LastOfferPromiseId = promiseId;
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return true;
        }, cancellationToken);

    public Task<PromiseOutcome> DeclineOfferAsync(int ownerId, Guid promiseId, CancellationToken cancellationToken) =>
        locks.RunAsync(ownerId, async () =>
        {
            var row = await RowOfOwnerAsync(ownerId, cancellationToken);
            if (row?.OfferSinceUtc is null || row.LastOfferPromiseId != promiseId)
            {
                return PromiseOutcome.NotFound;
            }

            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
            DateTime? now = Now();
            var answered = await db.Set<Promise>()
                .Where(line => line.Id == promiseId && line.OwnerId == ownerId && line.End == null && line.OfferAnswer == null)
                .ExecuteUpdateAsync(
                    set => set.SetProperty(line => line.OfferAnswer, PromiseOfferAnswer.No).SetProperty(line => line.OfferAnsweredUtc, now),
                    cancellationToken);
            if (answered == 0)
            {
                return PromiseOutcome.NotFound;
            }

            var lines = await db.Set<Promise>().AsNoTracking().Where(line => line.OwnerId == ownerId).ToListAsync(cancellationToken);
            var halted = PromiseOfferCount.Of(lines, row.OfferCounterSinceUtc).Wrong >= PromiseLimits.OfferHaltFromNo;
            if (halted)
            {
                row.OfferSinceUtc = null;
                row.OfferStoppedByCounterUtc = now;
                await db.SaveChangesAsync(cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);
            return halted ? PromiseOutcome.Halted : PromiseOutcome.Decided;
        }, cancellationToken);

    public Task NoteHelpAsync(int ownerId, Guid promiseId, CancellationToken cancellationToken) =>
        locks.RunAsync(ownerId, async () =>
        {
            var row = await RowOfOwnerAsync(ownerId, cancellationToken);
            if (row is null)
            {
                return false;
            }

            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
            DateTime? now = Now();
            // A use for today's still unanswered question is its yes, however the owner got there.
            var yes = row.LastOfferPromiseId == promiseId && row.LastOfferUtc >= StartOfToday()
                && await db.Set<Promise>()
                    .Where(line => line.Id == promiseId && line.OwnerId == ownerId && line.OfferAnswer == null)
                    .ExecuteUpdateAsync(
                        set => set.SetProperty(line => line.OfferAnswer, PromiseOfferAnswer.Yes)
                            .SetProperty(line => line.OfferAnsweredUtc, now),
                        cancellationToken) == 1;
            if (yes)
            {
                row.HelpedByOffer++;
            }
            else
            {
                row.HelpedByButton++;
            }

            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return true;
        }, cancellationToken);

    public async Task TidyAsync(CancellationToken cancellationToken)
    {
        var today = StartOfToday();
        foreach (var ownerId in await db.Set<PromiseSwitch>().Select(row => row.OwnerId).ToListAsync(cancellationToken))
        {
            await locks.RunAsync(ownerId, async () =>
            {
                await DeleteOfEarlierOwnerAsync(ownerId, cancellationToken);
                var ended = db.Set<Promise>().Where(line => line.OwnerId == ownerId && line.End != null);
                await ended.Where(line => line.EndedUtc < today).ExecuteUpdateAsync(
                    set => set.SetProperty(line => line.Matter, (string?)null)
                        .SetProperty(line => line.DueOn, (DateOnly?)null)
                        .SetProperty(line => line.RunId, (Guid?)null)
                        .SetProperty(line => line.QuoteStart, (int?)null)
                        .SetProperty(line => line.QuoteLength, (int?)null),
                    cancellationToken);
                var old = await ended.OrderByDescending(line => line.EndedUtc).ThenBy(line => line.Id)
                    .Skip(PromiseLimits.EndedRowsKept).Select(line => line.Id).ToListAsync(cancellationToken);
                await db.Set<Promise>().Where(line => old.Contains(line.Id) && line.EndedUtc < today).ExecuteDeleteAsync(cancellationToken);
                return true;
            }, cancellationToken);
        }
    }

    /// <summary>The tracked switch row of the present owner, read afresh; the caller holds the owner lock.</summary>
    private async Task<PromiseSwitch?> RowOfOwnerAsync(int ownerId, CancellationToken cancellationToken)
    {
        db.ChangeTracker.Clear();
        var row = await db.Set<PromiseSwitch>().SingleOrDefaultAsync(entry => entry.OwnerId == ownerId, cancellationToken);
        return row is not null && IsOfOwner(row, await OwnerCreatedAsync(ownerId, cancellationToken)) ? row : null;
    }

    private Task<int> ApplyAsync(IQueryable<Promise> one, PromiseDecision decision, CancellationToken cancellationToken)
    {
        DateTime? now = Now();
        var open = one.Where(line => line.End == null);
        return decision switch
        {
            PromiseDecision.Done => EndAsync(open, PromiseEnd.Done, now, cancellationToken),
            PromiseDecision.NotNeeded => EndAsync(open, PromiseEnd.NotNeeded, now, cancellationToken),
            PromiseDecision.NoPromise => open.ExecuteUpdateAsync(
                set => set.SetProperty(line => line.End, PromiseEnd.NoPromise)
                    .SetProperty(line => line.EndedUtc, now)
                    .SetProperty(line => line.Matter, (string?)null)
                    .SetProperty(line => line.DueOn, (DateOnly?)null)
                    .SetProperty(line => line.RunId, (Guid?)null)
                    .SetProperty(line => line.QuoteStart, (int?)null)
                    .SetProperty(line => line.QuoteLength, (int?)null),
                cancellationToken),
            PromiseDecision.Keep => open.Where(line => line.KeptUtc == null).ExecuteUpdateAsync(
                set => set.SetProperty(line => line.KeptUtc, now)
                    .SetProperty(line => line.RunId, (Guid?)null)
                    .SetProperty(line => line.QuoteStart, (int?)null)
                    .SetProperty(line => line.QuoteLength, (int?)null),
                cancellationToken),
            _ => one.Where(line => line.End != null && line.Matter != null).ExecuteUpdateAsync(
                set => set.SetProperty(line => line.End, (PromiseEnd?)null).SetProperty(line => line.EndedUtc, (DateTime?)null),
                cancellationToken),
        };
    }

    private static Task<int> EndAsync(IQueryable<Promise> open, PromiseEnd end, DateTime? now, CancellationToken cancellationToken) =>
        open.ExecuteUpdateAsync(
            set => set.SetProperty(line => line.End, end).SetProperty(line => line.EndedUtc, now), cancellationToken);

    /// <summary>Stops the reading when too many of the last ended lines were no promise; inside the click's transaction.</summary>
    private async Task<bool> HaltAsync(int ownerId, CancellationToken cancellationToken)
    {
        var row = await db.Set<PromiseSwitch>().SingleAsync(entry => entry.OwnerId == ownerId, cancellationToken);
        await db.Entry(row).ReloadAsync(cancellationToken);
        var lines = await db.Set<Promise>().AsNoTracking().Where(line => line.OwnerId == ownerId).ToListAsync(cancellationToken);
        if (row.StoppedByCounterUtc is not null || PromiseCount.Of(lines, row.CounterSinceUtc).Wrong < PromiseLimits.HaltFromWrong)
        {
            return false;
        }

        row.SinceUtc = null;
        row.LastLeft = 0;
        row.OfferSinceUtc = null;
        row.StoppedByCounterUtc = Now();
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    private Task<bool> OfRunAsync(
        int ownerId, DateTime since, Guid runId, Func<PromiseSwitch, Task> write, CancellationToken cancellationToken) =>
        locks.RunAsync(ownerId, async () =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            db.ChangeTracker.Clear();
            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
            var row = await db.Set<PromiseSwitch>().SingleOrDefaultAsync(entry => entry.OwnerId == ownerId, cancellationToken);
            if (row?.SinceUtc != since || !IsOfOwner(row, await OwnerCreatedAsync(ownerId, cancellationToken)))
            {
                return false;
            }

            var held = await db.Database
                .SqlQuery<Guid>($"SELECT id AS \"Value\" FROM conversation_runs WHERE id = {runId} FOR KEY SHARE")
                .ToListAsync(cancellationToken);
            if (held.Count == 0)
            {
                return false;
            }

            await write(row);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return true;
        }, cancellationToken);

    private static bool IsOfOwner(PromiseSwitch row, DateTime? ownerCreated) =>
        ownerCreated is not null && row.OwnerCreatedUtc == ownerCreated;

    private Task<DateTime?> OwnerCreatedAsync(int ownerId, CancellationToken cancellationToken) =>
        db.Set<OwnerAccount>().Where(owner => owner.Id == ownerId).Select(owner => (DateTime?)owner.CreatedUtc)
            .SingleOrDefaultAsync(cancellationToken);

    /// <summary>Removes everything an earlier owner left; the caller holds the owner lock.</summary>
    private async Task DeleteOfEarlierOwnerAsync(int ownerId, CancellationToken cancellationToken)
    {
        var row = await db.Set<PromiseSwitch>().AsNoTracking().SingleOrDefaultAsync(entry => entry.OwnerId == ownerId, cancellationToken);
        if (row is null || IsOfOwner(row, await OwnerCreatedAsync(ownerId, cancellationToken)))
        {
            return;
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.Set<Promise>().Where(line => line.OwnerId == ownerId).ExecuteDeleteAsync(cancellationToken);
        await db.Set<PromiseMessage>().Where(mark => mark.OwnerId == ownerId).ExecuteDeleteAsync(cancellationToken);
        await db.Set<PromiseSwitch>().Where(entry => entry.OwnerId == ownerId).ExecuteDeleteAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        db.ChangeTracker.Clear();
    }

    /// <summary>The start of the present local day; where midnight is skipped, one hour later.</summary>
    private DateTime StartOfToday()
    {
        var zone = clock.LocalTimeZone;
        var midnight = DateTime.SpecifyKind(TimeZoneInfo.ConvertTimeFromUtc(Now(), zone).Date, DateTimeKind.Unspecified);
        return TimeZoneInfo.ConvertTimeToUtc(zone.IsInvalidTime(midnight) ? midnight.AddHours(1) : midnight, zone);
    }

    private DateTime Now() => clock.GetUtcNow().UtcDateTime;
}
