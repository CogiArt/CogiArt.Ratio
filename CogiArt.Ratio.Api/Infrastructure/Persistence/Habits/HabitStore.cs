// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth.Accounts;
using CogiArt.Ratio.Api.Application.Habits;
using CogiArt.Ratio.Api.Application.Reading;
using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Api.Domain.Habits;
using CogiArt.Ratio.Api.Domain.Memory;
using CogiArt.Ratio.Api.Infrastructure.Persistence.Memory;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Ratio.Api.Infrastructure.Persistence.Habits;

/// <summary>
/// The tables of the supposed habits (scoped). Every write runs under the owner's memory lock; a write that touches evidence first locks
/// the runs. Rows of an earlier owner neither show nor count and are removed.
/// </summary>
/// <param name="db">Ratio's database context</param>
/// <param name="clock">The time source</param>
/// <param name="locks">Serialises the writing operations of one owner</param>
public sealed class HabitStore(RatioDbContext db, TimeProvider clock, MemoryOwnerLocks locks) : IHabitStore
{
    public async Task<MemoryHabitSwitch?> SwitchAsync(int ownerId, CancellationToken cancellationToken)
    {
        var row = await db.Set<MemoryHabitSwitch>().AsNoTracking().SingleOrDefaultAsync(entry => entry.OwnerId == ownerId, cancellationToken);
        return row is not null && IsOfOwner(row, await OwnerCreatedAsync(ownerId, cancellationToken)) ? row : null;
    }

    public async Task<IReadOnlyList<int>> OwnersAsync(CancellationToken cancellationToken)
    {
        var switched = await db.Set<MemoryHabitSwitch>().Where(row => row.SinceUtc != null).Select(row => row.OwnerId)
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

    public Task SetHabitSwitchAsync(int ownerId, bool enabled, CancellationToken cancellationToken) =>
        locks.RunAsync(ownerId, async () =>
        {
            await DeleteOfEarlierOwnerAsync(ownerId, cancellationToken);
            var row = await TrackedSwitchAsync(ownerId, cancellationToken);
            if (row is null)
            {
                row = new MemoryHabitSwitch { OwnerId = ownerId };
                db.Add(row);
            }

            if (!enabled)
            {
                row.SinceUtc = null;
            }
            else
            {
                if (row.StoppedUtc is not null)
                {
                    row.StoppedUtc = null;
                    row.WrongAnswers = [];
                }

                row.SinceUtc ??= Now();
                row.OwnerCreatedUtc = await OwnerCreatedAsync(ownerId, cancellationToken);
            }

            await db.SaveChangesAsync(cancellationToken);
            return true;
        }, cancellationToken);

    public async Task<IReadOnlyList<HabitWithEvidence>> HabitsAsync(int ownerId, CancellationToken cancellationToken)
    {
        if (await SwitchAsync(ownerId, cancellationToken) is null)
        {
            return [];
        }

        var habits = await db.Set<MemoryHabit>().AsNoTracking().Where(habit => habit.OwnerId == ownerId)
            .OrderBy(habit => habit.FoundUtc).ThenBy(habit => habit.Id).ToListAsync(cancellationToken);
        var ids = habits.Select(habit => habit.Id).ToList();
        var evidence = (await db.Set<MemoryHabitEvidence>().AsNoTracking().Where(entry => ids.Contains(entry.HabitId))
            .ToListAsync(cancellationToken)).ToLookup(entry => entry.HabitId);
        return habits.Select(habit => new HabitWithEvidence(habit, evidence[habit.Id].ToList())).ToList();
    }

    public Task<bool> BeginAsync(
        int ownerId, DateTime since, DateTime startedUtc, int messages, int leftOut, CancellationToken cancellationToken) =>
        WhileOnAsync(ownerId, since, async row =>
        {
            row.LastRoundUtc = startedUtc;
            row.LastMessages = messages;
            row.LastLeftOut = leftOut;
            row.LastNamed = 0;
            row.LastNotKept = 0;
            await db.SaveChangesAsync(cancellationToken);
        }, cancellationToken);

    public Task<bool> StoreAsync(
        int ownerId, DateTime since, DateTime startedUtc, HabitReadingResult result, CancellationToken cancellationToken) =>
        WhileOnAsync(ownerId, since, async row =>
        {
            var used = result.Added.Concat(result.Refound.Select(habit => habit.Found))
                .SelectMany(habit => habit.Messages).Select(message => message.RunId).Distinct().ToList();
            var held = await HabitRunLock.TakeAsync(db, ownerId, null, used, cancellationToken);
            var kept = result.SeenIds.Count;
            foreach (var habit in result.Added)
            {
                var messages = Held(habit, held);
                if (HabitMessages.AreEnough(messages))
                {
                    var stored = new MemoryHabit
                    {
                        Id = Guid.NewGuid(),
                        OwnerId = ownerId,
                        Sentence = habit.Sentence,
                        State = HabitState.Waiting,
                        FoundUtc = startedUtc,
                    };
                    db.Add(stored);
                    db.AddRange(messages.Select(message => EvidenceOf(stored.Id, message)));
                    kept++;
                }
            }

            foreach (var habit in result.Refound)
            {
                kept += await RenewAsync(ownerId, habit, Held(habit.Found, held), cancellationToken) ? 1 : 0;
            }

            row.LastCompletedUtc = startedUtc;
            row.LastNamed = result.Named;
            row.LastNotKept = result.Named - kept;
            await db.SaveChangesAsync(cancellationToken);
            await CountMissedAsync(ownerId, result, cancellationToken);
        }, cancellationToken);

    public Task<HabitOutcome> RefuseHabitAsync(int ownerId, Guid habitId, HabitRefusal refusal, CancellationToken cancellationToken) =>
        locks.RunAsync(ownerId, async () =>
        {
            if (await SwitchAsync(ownerId, cancellationToken) is null)
            {
                return HabitOutcome.NotFound;
            }

            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
            await HabitRunLock.TakeAsync(db, ownerId, habitId, [], cancellationToken);
            var shown = db.Set<MemoryHabit>().Where(habit =>
                habit.Id == habitId && habit.OwnerId == ownerId && habit.State == HabitState.Waiting && habit.ShownUtc != null);
            var changed = refusal == HabitRefusal.TooPrivate
                ? await shown.ExecuteDeleteAsync(cancellationToken)
                : await RefuseHabitAsync(shown, cancellationToken);
            if (changed == 0)
            {
                return HabitOutcome.NotFound;
            }

            await db.Set<MemoryHabitEvidence>().Where(entry => entry.HabitId == habitId).ExecuteDeleteAsync(cancellationToken);
            var row = (await TrackedSwitchAsync(ownerId, cancellationToken))!;
            if (refusal != HabitRefusal.TooPrivate)
            {
                HabitAnswers.Note(row, refusal == HabitRefusal.NotRight);
            }

            var halted = refusal == HabitRefusal.TooPrivate || row.WrongAnswers.Count(wrong => wrong) >= HabitLimits.HaltFromWrong;
            if (halted)
            {
                row.SinceUtc = null;
                row.StoppedUtc = Now();
            }

            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return halted ? HabitOutcome.Halted : HabitOutcome.Declined;
        }, cancellationToken);

    public Task DeleteAllAsync(int ownerId, CancellationToken cancellationToken) =>
        locks.RunAsync(ownerId, async () =>
        {
            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
            await DeleteHabitsAsync(ownerId, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return true;
        }, cancellationToken);

    public async Task PurgeAsync(DateTime? declinedCutoff, CancellationToken cancellationToken)
    {
        if (declinedCutoff is { } cutoff)
        {
            await db.Set<MemoryHabit>().Where(habit => habit.State == HabitState.Declined && habit.DeclinedUtc <= cutoff)
                .ExecuteDeleteAsync(cancellationToken);
        }

        foreach (var ownerId in await db.Set<MemoryHabitSwitch>().Select(row => row.OwnerId).ToListAsync(cancellationToken))
        {
            await locks.RunAsync(ownerId, async () =>
            {
                await DeleteOfEarlierOwnerAsync(ownerId, cancellationToken);
                await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
                await HabitRunLock.TakeAsync(db, ownerId, null, [], cancellationToken);
                await db.Set<MemoryHabit>()
                    .Where(habit => habit.OwnerId == ownerId && habit.State == HabitState.Waiting
                        && db.Set<MemoryHabitEvidence>().Count(entry => entry.HabitId == habit.Id) < HabitLimits.EvidenceToStay)
                    .ExecuteDeleteAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                return true;
            }, cancellationToken);
        }
    }

    /// <summary>
    /// Replaces sentence and evidence together, only while the habit still waits unseen. The new evidence is written before the old is
    /// removed: the trigger drops a waiting habit whose evidence runs short.
    /// </summary>
    private async Task<bool> RenewAsync(
        int ownerId, RefoundHabit refound, IReadOnlyList<ReadingMessage> messages, CancellationToken cancellationToken)
    {
        var habit = await db.Set<MemoryHabit>().SingleOrDefaultAsync(
            row => row.Id == refound.HabitId && row.OwnerId == ownerId && row.State == HabitState.Waiting && row.ShownUtc == null,
            cancellationToken);
        if (habit is null || !HabitMessages.AreEnough(messages))
        {
            return false;
        }

        habit.Sentence = refound.Found.Sentence;
        habit.Missed = 0;
        if (refound.Card is { } card)
        {
            habit.ShownSentence = card.Sentence;
            habit.Kind = card.Kind;
            habit.Keywords = card.Keywords.ToList();
            habit.ShownUtc = Now();
        }

        var runIds = messages.Select(message => message.RunId).ToList();
        var old = db.Set<MemoryHabitEvidence>().Where(entry => entry.HabitId == habit.Id);
        var known = await old.Select(entry => entry.RunId).ToListAsync(cancellationToken);
        db.AddRange(messages.Where(message => !known.Contains(message.RunId)).Select(message => EvidenceOf(habit.Id, message)));
        await db.SaveChangesAsync(cancellationToken);
        await old.Where(entry => !runIds.Contains(entry.RunId)).ExecuteDeleteAsync(cancellationToken);
        return true;
    }

    private async Task CountMissedAsync(int ownerId, HabitReadingResult result, CancellationToken cancellationToken)
    {
        var waiting = db.Set<MemoryHabit>().Where(habit => habit.OwnerId == ownerId && habit.State == HabitState.Waiting);
        await waiting.Where(habit => result.SeenIds.Contains(habit.Id))
            .ExecuteUpdateAsync(set => set.SetProperty(habit => habit.Missed, 0), cancellationToken);
        await waiting.Where(habit => result.MissedIds.Contains(habit.Id))
            .ExecuteUpdateAsync(set => set.SetProperty(habit => habit.Missed, habit => habit.Missed + 1), cancellationToken);
        await waiting.Where(habit => habit.Missed >= HabitLimits.MissedToFall || result.DroppedIds.Contains(habit.Id))
            .ExecuteDeleteAsync(cancellationToken);
    }

    private Task<int> RefuseHabitAsync(IQueryable<MemoryHabit> shown, CancellationToken cancellationToken)
    {
        DateTime? now = Now();
        return shown.ExecuteUpdateAsync(
            set => set.SetProperty(habit => habit.State, HabitState.Declined)
                .SetProperty(habit => habit.DeclinedUtc, now)
                .SetProperty(habit => habit.ShownSentence, (string?)null)
                .SetProperty(habit => habit.Kind, (MemoryKind?)null)
                .SetProperty(habit => habit.Keywords, new List<string>()),
            cancellationToken);
    }

    /// <summary>Runs the body in a transaction under the owner lock while the switch is on since the given moment.</summary>
    private Task<bool> WhileOnAsync(int ownerId, DateTime since, Func<MemoryHabitSwitch, Task> body, CancellationToken cancellationToken) =>
        locks.RunAsync(ownerId, async () =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            db.ChangeTracker.Clear();
            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
            var row = await TrackedSwitchAsync(ownerId, cancellationToken);
            if (row?.SinceUtc != since || !IsOfOwner(row, await OwnerCreatedAsync(ownerId, cancellationToken)))
            {
                return false;
            }

            await body(row);
            await transaction.CommitAsync(cancellationToken);
            return true;
        }, cancellationToken);

    private async Task<MemoryHabitSwitch?> TrackedSwitchAsync(int ownerId, CancellationToken cancellationToken)
    {
        var row = await db.Set<MemoryHabitSwitch>().SingleOrDefaultAsync(entry => entry.OwnerId == ownerId, cancellationToken);
        if (row is not null)
        {
            await db.Entry(row).ReloadAsync(cancellationToken);
        }

        return row;
    }

    private static List<ReadingMessage> Held(FoundHabit habit, IReadOnlySet<Guid> held) =>
        habit.Messages.Where(message => held.Contains(message.RunId)).ToList();

    private static MemoryHabitEvidence EvidenceOf(Guid habitId, ReadingMessage message) =>
        new() { HabitId = habitId, RunId = message.RunId, ConversationId = message.ConversationId };

    private static bool IsOfOwner(MemoryHabitSwitch row, DateTime? ownerCreated) =>
        ownerCreated is not null && row.OwnerCreatedUtc == ownerCreated;

    private Task<DateTime?> OwnerCreatedAsync(int ownerId, CancellationToken cancellationToken) =>
        db.Set<OwnerAccount>().Where(owner => owner.Id == ownerId).Select(owner => (DateTime?)owner.CreatedUtc)
            .SingleOrDefaultAsync(cancellationToken);

    /// <summary>Removes everything an earlier owner left; the caller holds the owner lock.</summary>
    private async Task DeleteOfEarlierOwnerAsync(int ownerId, CancellationToken cancellationToken)
    {
        var row = await db.Set<MemoryHabitSwitch>().AsNoTracking().SingleOrDefaultAsync(entry => entry.OwnerId == ownerId, cancellationToken);
        if (row is null || IsOfOwner(row, await OwnerCreatedAsync(ownerId, cancellationToken)))
        {
            return;
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await DeleteHabitsAsync(ownerId, cancellationToken);
        await db.Set<MemoryHabitSwitch>().Where(entry => entry.OwnerId == ownerId).ExecuteDeleteAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        db.ChangeTracker.Clear();
    }

    /// <summary>Every habit of the owner, the runs of the evidence locked first; the caller holds lock and transaction.</summary>
    private async Task DeleteHabitsAsync(int ownerId, CancellationToken cancellationToken)
    {
        await HabitRunLock.TakeAsync(db, ownerId, null, [], cancellationToken);
        await db.Set<MemoryHabit>().Where(habit => habit.OwnerId == ownerId).ExecuteDeleteAsync(cancellationToken);
    }

    private DateTime Now() => clock.GetUtcNow().UtcDateTime;
}
