// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Domain.Habits;

namespace CogiArt.Ratio.Api.Application.Habits;

/// <summary>The tables of the supposed habits. No prompt, selection, search, pass or tool may use it.</summary>
public interface IHabitStore
{
    /// <summary>The owner's switch; null when there is none or it belongs to an earlier owner.</summary>
    Task<MemoryHabitSwitch?> SwitchAsync(int ownerId, CancellationToken cancellationToken);

    /// <summary>The owners whose reading is on.</summary>
    Task<IReadOnlyList<int>> OwnersAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Turns the reading on or off; turning on while it is on keeps the beginning, turning on after it stopped itself forgets the
    /// answers that stopped it. Only the owner's route calls it.
    /// </summary>
    Task SetHabitSwitchAsync(int ownerId, bool enabled, CancellationToken cancellationToken);

    /// <summary>Every supposed habit of the owner with its evidence, oldest first.</summary>
    Task<IReadOnlyList<HabitWithEvidence>> HabitsAsync(int ownerId, CancellationToken cancellationToken);

    /// <summary>Writes the start and the extent of a reading directly before its first call.</summary>
    /// <returns>False when the switch changed; nothing may be sent then</returns>
    Task<bool> BeginAsync(int ownerId, DateTime since, DateTime startedUtc, int messages, int leftOut, CancellationToken cancellationToken);

    /// <summary>
    /// Stores a whole reading in one transaction under the owner lock, only while the switch is on since the same moment. Evidence whose
    /// run is gone falls out; what the owner answered meanwhile stays answered.
    /// </summary>
    /// <returns>False when nothing was stored because the switch changed</returns>
    Task<bool> StoreAsync(int ownerId, DateTime since, DateTime startedUtc, HabitReadingResult result, CancellationToken cancellationToken);

    /// <summary>The owner's no to a shown habit; in the same transaction the reading stops itself when its limit is reached.</summary>
    Task<HabitOutcome> RefuseHabitAsync(int ownerId, Guid habitId, HabitRefusal refusal, CancellationToken cancellationToken);

    /// <summary>Removes every supposed habit of the owner, the declined ones too; the switch stays.</summary>
    Task DeleteAllAsync(int ownerId, CancellationToken cancellationToken);

    /// <summary>Removes habits declined at or before the moment (null keeps all), what an earlier owner left, and waiting ones
    /// two deletions at the same moment left with too little evidence.</summary>
    Task PurgeAsync(DateTime? declinedCutoff, CancellationToken cancellationToken);
}
