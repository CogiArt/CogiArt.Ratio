// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Domain.Habits;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Ratio.Api.Infrastructure.Persistence.Habits;

/// <summary>
/// The supposed habit an activation of the memory consumes: its runs are locked, the habit is marked for removal in both languages and
/// the answer is noted, so all of it is saved together with the item. Called by that activation alone, inside its transaction.
/// </summary>
internal static class HabitActivation
{
    /// <param name="db">The context, inside a transaction</param>
    /// <param name="ownerId">The owner</param>
    /// <param name="habitId">The habit the owner said yes to</param>
    /// <returns>False when no shown habit waits under this id</returns>
    internal static async Task<bool> TakeAsync(RatioDbContext db, int ownerId, Guid habitId, CancellationToken cancellationToken)
    {
        await HabitRunLock.TakeAsync(db, ownerId, habitId, [], cancellationToken);
        var habit = await db.Set<MemoryHabit>().AsNoTracking().SingleOrDefaultAsync(
            row => row.Id == habitId && row.OwnerId == ownerId && row.State == HabitState.Waiting && row.ShownUtc != null, cancellationToken);
        var switched = await db.Set<MemoryHabitSwitch>().SingleOrDefaultAsync(row => row.OwnerId == ownerId, cancellationToken);
        if (habit is null || switched is null)
        {
            return false;
        }

        HabitAnswers.Note(switched, false);
        db.Remove(habit);
        return true;
    }
}
