// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Domain.Memory;

namespace CogiArt.Ratio.Api.Application.Memory;

/// <summary>
/// The memory's storage, per owner. Activation is the only way an item becomes active; it is called only by the owner's memory route
/// (the owner's click) and by the pass for an explicit command in the owner's speech (<c>MemoryActivationGuardTests</c>). Every method
/// that lists, finds or offers candidates first sets candidates past their expiry to Expired (no background job); <c>CurrentAsync</c>, the read of a run view, and <c>CountWaitingAsync</c> write nothing and only leave overdue cards out.
/// </summary>
public interface IMemoryStore
{
    Task<IReadOnlyList<MemoryItem>> ActiveItemsAsync(int ownerId, CancellationToken cancellationToken);

    Task<IReadOnlyList<MemoryCandidate>> RecentRejectionsAsync(int ownerId, int limit, CancellationToken cancellationToken);

    Task<IReadOnlyList<MemoryCandidate>> WaitingCandidatesAsync(int ownerId, CancellationToken cancellationToken);

    /// <summary>How many <see cref="WaitingCandidatesAsync"/> would list; a pure count that expires and locks nothing.</summary>
    Task<int> CountWaitingAsync(int ownerId, CancellationToken cancellationToken);

    /// <summary>The ids of every candidate that came from the conversation, decided ones included.</summary>
    Task<IReadOnlyList<Guid>> ConversationCandidateIdsAsync(int ownerId, Guid conversationId, CancellationToken cancellationToken);

    Task<MemoryCandidate?> FindWaitingCandidateAsync(int ownerId, Guid candidateId, CancellationToken cancellationToken);

    Task<MemoryCandidate?> AddCandidateAsync(MemoryCandidate candidate, CancellationToken cancellationToken);

    /// <summary>Adds a proposal the owner asked for again in typed words: a text or sentence that was rejected or withdrawn does not stop it.</summary>
    Task<MemoryCandidate> AskAgainAsync(MemoryCandidate candidate, CancellationToken cancellationToken);

    /// <summary>A waiting heard proposal the owner has now said himself: the mark goes and his sentence becomes its quote; any other stays as it is.</summary>
    Task MarkTypedAsync(int ownerId, Guid candidateId, string quote, CancellationToken cancellationToken);

    /// <summary>Hands out the unoffered proposals of this conversation by its dose and every unoffered fact about the owner.</summary>
    /// <param name="passProposalIds">The proposals of this pass in the order it named them</param>
    /// <param name="commandedIds">Waiting proposals handed out in this conversation whatever its dose</param>
    Task<MemoryOffer> OfferAsync(
        int ownerId, Guid conversationId, IReadOnlyList<Guid> passProposalIds, IReadOnlyList<Guid> commandedIds, CancellationToken cancellationToken);

    Task<MemoryActivationResult> ActivateItemAsync(MemoryActivation activation, CancellationToken cancellationToken);

    Task<MemoryOutcome> RejectCandidateAsync(int ownerId, Guid candidateId, CancellationToken cancellationToken);

    /// <param name="kind">The new kind, or null to keep the kind</param>
    /// <param name="keywords">The new keywords, or null to keep them (an always-on result clears them when none are given)</param>
    Task<MemoryOutcome> ChangeItemAsync(
        int ownerId, Guid itemId, string text, MessageSegmentKind textKind, MemoryKind? kind, IReadOnlyList<string>? keywords, CancellationToken cancellationToken);

    Task<MemoryOutcome> WithdrawItemAsync(int ownerId, Guid itemId, CancellationToken cancellationToken);

    Task<MemoryOutcome> DeleteItemAsync(int ownerId, Guid itemId, CancellationToken cancellationToken);

    Task<MemoryOutcome> DeleteCandidateAsync(int ownerId, Guid candidateId, CancellationToken cancellationToken);

    Task<MemoryOverview> OverviewAsync(int ownerId, CancellationToken cancellationToken);

    /// <param name="doseConversationId">The conversation whose waiting candidates are counted, or null to count none</param>
    Task<MemoryCurrent> CurrentAsync(
        int ownerId, IReadOnlyCollection<Guid> candidateIds, IReadOnlyCollection<Guid> itemIds, Guid? doseConversationId, CancellationToken cancellationToken);
}
