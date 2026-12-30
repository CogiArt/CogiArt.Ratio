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

    /// <summary>
    /// Writes the try of a message before it is sent and counts it off the messages left; the first of a round also sets the round's
    /// time and numbers.
    /// </summary>
    /// <param name="waiting">The messages waiting before this one is sent, this one included</param>
    /// <returns>False, and nothing written, when the switch has another beginning or the run is gone</returns>
    Task<bool> BeginTryAsync(
        int ownerId, DateTime since, Guid runId, bool firstOfRound, int waiting, CancellationToken cancellationToken);

    /// <summary>Stores the kept lines of one message and marks it read, in one transaction.</summary>
    /// <param name="guardAnswered">False when a guard call about the message brought no content or an empty one; the message is then counted</param>
    /// <returns>False, and nothing stored, when the switch has another beginning or the run is gone</returns>
    Task<bool> StoreAsync(
        int ownerId, DateTime since, Guid runId, IReadOnlyList<Promise> lines, int notKept, bool guardAnswered,
        CancellationToken cancellationToken);

    /// <summary>Counts a message whose finder call brought no usable answer; it is not marked read.</summary>
    /// <returns>False, and nothing written, when the switch has another beginning or the run is gone</returns>
    Task<bool> MarkUnansweredAsync(int ownerId, DateTime since, Guid runId, CancellationToken cancellationToken);

    /// <summary>The owner's click, counted in the same transaction.</summary>
    Task<PromiseOutcome> DecideAsync(int ownerId, Guid promiseId, PromiseDecision decision, CancellationToken cancellationToken);

    /// <summary>Turns the offers of help on or off; turning on after the counter stopped them starts the counter anew.</summary>
    /// <returns>False, and nothing written, when they are to be turned on while the reading is off</returns>
    Task<bool> SetOfferSwitchAsync(int ownerId, bool enabled, CancellationToken cancellationToken);

    /// <summary>Notes the offer of an open line that was never offered, unless one was made on this local day.</summary>
    /// <returns>True when the line is today's offer now, noted by this call or an earlier one</returns>
    Task<bool> NoteOfferAsync(int ownerId, Guid promiseId, CancellationToken cancellationToken);

    /// <summary>The owner's no to the last offer, counted in the same transaction. A yes is noted only by a run.</summary>
    Task<PromiseOutcome> DeclineOfferAsync(int ownerId, Guid promiseId, CancellationToken cancellationToken);

    /// <summary>
    /// Counts a run started with help for a line: today's still unanswered offer is answered with yes and counted for the offer, anything
    /// else counts for the button.
    /// </summary>
    Task NoteHelpAsync(int ownerId, Guid promiseId, CancellationToken cancellationToken);

    /// <summary>
    /// Takes text, day, quote place and run from every line ended before the present local day and keeps the newest ended ones only,
    /// switch on or off; a line ended today stays whole and can be taken back.
    /// </summary>
    Task TidyAsync(CancellationToken cancellationToken);
}
