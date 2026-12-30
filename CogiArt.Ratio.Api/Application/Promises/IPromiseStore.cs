// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Domain.Promises;

namespace CogiArt.Ratio.Api.Application.Promises;

/// <summary>The tables of the promises. No prompt, selection, search or pass may use it.</summary>
public interface IPromiseStore
{
    /// <summary>The switch row of the present owner, or null.</summary>
    Task<PromiseSwitch?> SwitchAsync(int ownerId, CancellationToken cancellationToken);

    /// <summary>The present owners whose switch is on.</summary>
    Task<IReadOnlyList<int>> OwnersAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Turns the reading on or off; turning on while it is on keeps the beginning, turning on after the counter stopped it starts the
    /// counter anew. Only the owner's route calls it.
    /// </summary>
    Task SetSwitchAsync(int ownerId, bool enabled, CancellationToken cancellationToken);

    /// <summary>Every line of the present owner.</summary>
    Task<IReadOnlyList<Promise>> PromisesAsync(int ownerId, CancellationToken cancellationToken);

    Task<IReadOnlyList<PromiseMessage>> MessagesAsync(int ownerId, CancellationToken cancellationToken);

    /// <summary>Writes the try of a message before it is sent; the first of a round also sets the round's time and numbers.</summary>
    /// <returns>False, and nothing written, when the switch has another beginning or the run is gone</returns>
    Task<bool> BeginTryAsync(
        int ownerId, DateTime since, Guid runId, bool firstOfRound, int leftByCap, CancellationToken cancellationToken);

    /// <summary>Stores the kept lines of one message and marks it read, in one transaction.</summary>
    /// <returns>False, and nothing stored, when the switch has another beginning or the run is gone</returns>
    Task<bool> StoreAsync(
        int ownerId, DateTime since, Guid runId, IReadOnlyList<Promise> lines, int notKept, CancellationToken cancellationToken);

    /// <summary>Adds the messages the round did not reach in its hours.</summary>
    Task LeaveAsync(int ownerId, int count, CancellationToken cancellationToken);

    /// <summary>The owner's click, counted in the same transaction.</summary>
    Task<PromiseOutcome> DecideAsync(int ownerId, Guid promiseId, PromiseDecision decision, CancellationToken cancellationToken);

    /// <summary>Takes text, day, quote place and run from every ended line and keeps the newest ended ones only, switch on or off.</summary>
    Task TidyAsync(CancellationToken cancellationToken);
}
