// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.EntityFrameworkCore;

namespace CogiArt.Ratio.Api.Infrastructure.Persistence.Habits;

/// <summary>
/// Locks the runs behind the owner's supposed habits against deletion, in the order of their ids, before a transaction touches the
/// evidence: a deletion of a conversation locks run first and evidence second, so every writer here takes the same order.
/// </summary>
internal static class HabitRunLock
{
    /// <param name="db">The context, inside a transaction</param>
    /// <param name="ownerId">The owner</param>
    /// <param name="habitId">One habit, or null for all of the owner's</param>
    /// <param name="alsoRunIds">Further runs the transaction is about to use as evidence</param>
    /// <returns>The runs that exist and are now held</returns>
    internal static async Task<IReadOnlySet<Guid>> TakeAsync(
        RatioDbContext db, int ownerId, Guid? habitId, IReadOnlyCollection<Guid> alsoRunIds, CancellationToken cancellationToken)
    {
        var all = habitId is null;
        var one = habitId ?? Guid.Empty;
        var also = alsoRunIds.ToArray();
        var held = await db.Database
            .SqlQuery<Guid>(
                $"""
                SELECT run.id AS "Value" FROM conversation_runs run
                WHERE run.id = ANY({also}) OR run.id IN (
                    SELECT evidence.run_id FROM memory_habit_evidence evidence
                    JOIN memory_habits habit ON habit.id = evidence.habit_id
                    WHERE habit.owner_id = {ownerId} AND ({all} OR habit.id = {one}))
                ORDER BY run.id
                FOR KEY SHARE OF run
                """)
            .ToListAsync(cancellationToken);
        return held.ToHashSet();
    }
}
