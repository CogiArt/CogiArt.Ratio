// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Domain.Reading;

namespace CogiArt.Ratio.Api.Application.Reading;

/// <summary>The tables of the weekly reading. No prompt, selection, pass or tool may use it.</summary>
public interface IReadingStore
{
    Task<MemoryLongTurnSwitch?> LongTurnSwitchAsync(int ownerId, CancellationToken cancellationToken);

    Task<IReadOnlyList<int>> LongTurnOwnersAsync(CancellationToken cancellationToken);

    /// <summary>Turns the reading on or off; turning on while it is on keeps the beginning. Only the owner's route calls it.</summary>
    Task SetLongTurnSwitchAsync(int ownerId, bool enabled, CancellationToken cancellationToken);

    /// <summary>The last reading of the present owner; earlier owners' readings never count, here and in the two below.</summary>
    Task<MemoryReading?> LastReadingAsync(int ownerId, CancellationToken cancellationToken);

    /// <summary>The last reading that sent at least one call, whatever its outcome.</summary>
    Task<MemoryReading?> LastSentReadingAsync(int ownerId, CancellationToken cancellationToken);

    Task<MemoryReading?> LastCompletedReadingAsync(int ownerId, CancellationToken cancellationToken);

    /// <summary>Stores the record row or its new state.</summary>
    Task SaveReadingAsync(MemoryReading reading, CancellationToken cancellationToken);

    /// <summary>Marks every reading still running as interrupted (after a start).</summary>
    Task SettleInterruptedAsync(CancellationToken cancellationToken);

    /// <summary>Every guess of the owner, newest first.</summary>
    Task<IReadOnlyList<MemoryGuess>> GuessesAsync(int ownerId, CancellationToken cancellationToken);

    /// <summary>The evidence of the owner's guesses.</summary>
    Task<IReadOnlyList<MemoryGuessEvidence>> EvidenceAsync(int ownerId, CancellationToken cancellationToken);

    /// <summary>The shown guesses that wait, oldest first.</summary>
    Task<IReadOnlyList<GuessWithEvidence>> ShownAsync(int ownerId, CancellationToken cancellationToken);

    /// <summary>
    /// Stores the proposals of a reading in one transaction under the owner lock, only while the switch is on since the same moment
    /// and only those whose run still exists, shows what may be shown and writes the reading's final row.
    /// </summary>
    /// <returns>False when nothing was stored because the switch changed or the reading was cancelled</returns>
    Task<bool> StoreAsync(MemoryReading reading, DateTime since, IReadOnlyList<GuessProposal> proposals, CancellationToken cancellationToken);

    /// <summary>Shows waiting guesses, at most the period's number, while the switch is on.</summary>
    Task ReleaseAsync(int ownerId, CancellationToken cancellationToken);

    /// <summary>Declines a shown waiting guess and removes its evidence; false when there is none.</summary>
    Task<bool> DeclineGuessAsync(int ownerId, Guid guessId, CancellationToken cancellationToken);

    Task DeleteAllAsync(int ownerId, CancellationToken cancellationToken);

    /// <summary>Removes declined guesses of at or before <paramref name="declinedCutoff"/> (null keeps all) and old records.</summary>
    Task PurgeAsync(DateTime? declinedCutoff, DateTime recordCutoff, CancellationToken cancellationToken);
}
