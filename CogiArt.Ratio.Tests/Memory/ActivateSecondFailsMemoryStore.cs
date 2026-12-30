// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Application.Memory;
using CogiArt.Ratio.Api.Domain.Memory;

namespace CogiArt.Ratio.Tests.Memory;

/// <summary>
/// A memory store that passes every call to the real store, except that the second activation of an item fails, as a store does when the connection
/// breaks after the first command was already stored.
/// </summary>
/// <param name="inner">The real store</param>
internal sealed class ActivateSecondFailsMemoryStore(IMemoryStore inner) : IMemoryStore
{
    private int activations;

    private const string Broken = "The memory database broke at the second activation (test).";

    public Task<IReadOnlyList<MemoryItem>> ActiveItemsAsync(int ownerId, CancellationToken cancellationToken) => inner.ActiveItemsAsync(ownerId, cancellationToken);

    public Task<IReadOnlyList<MemoryCandidate>> RecentRejectionsAsync(int ownerId, int limit, CancellationToken cancellationToken) =>
        inner.RecentRejectionsAsync(ownerId, limit, cancellationToken);

    public Task<int> CountWaitingAsync(int ownerId, CancellationToken cancellationToken) =>
        inner.CountWaitingAsync(ownerId, cancellationToken);

    public Task<IReadOnlyList<MemoryCandidate>> WaitingCandidatesAsync(int ownerId, CancellationToken cancellationToken) =>
        inner.WaitingCandidatesAsync(ownerId, cancellationToken);

    public Task<IReadOnlyList<Guid>> ConversationCandidateIdsAsync(int ownerId, Guid conversationId, CancellationToken cancellationToken) =>
        inner.ConversationCandidateIdsAsync(ownerId, conversationId, cancellationToken);

    public Task<MemoryCandidate?> FindWaitingCandidateAsync(int ownerId, Guid candidateId, CancellationToken cancellationToken) =>
        inner.FindWaitingCandidateAsync(ownerId, candidateId, cancellationToken);

    public Task<MemoryCandidate?> AddCandidateAsync(MemoryCandidate candidate, CancellationToken cancellationToken) =>
        inner.AddCandidateAsync(candidate, cancellationToken);

    public Task<MemoryCandidate> AskAgainAsync(MemoryCandidate candidate, CancellationToken cancellationToken) =>
        inner.AskAgainAsync(candidate, cancellationToken);

    public Task MarkTypedAsync(int ownerId, Guid candidateId, string quote, CancellationToken cancellationToken) =>
        inner.MarkTypedAsync(ownerId, candidateId, quote, cancellationToken);

    public Task<MemoryOffer> OfferAsync(int ownerId, Guid conversationId, IReadOnlyList<Guid> passProposalIds, IReadOnlyList<Guid> commandedIds, CancellationToken cancellationToken) =>
        inner.OfferAsync(ownerId, conversationId, passProposalIds, commandedIds, cancellationToken);

    public Task<MemoryActivationResult> ActivateItemAsync(MemoryActivation activation, CancellationToken cancellationToken) =>
        ++activations == 2
            ? Task.FromException<MemoryActivationResult>(new InvalidOperationException(Broken))
            : inner.ActivateItemAsync(activation, cancellationToken);

    public Task<MemoryOutcome> RejectCandidateAsync(int ownerId, Guid candidateId, CancellationToken cancellationToken) =>
        inner.RejectCandidateAsync(ownerId, candidateId, cancellationToken);

    public Task<MemoryOutcome> ChangeItemAsync(int ownerId, Guid itemId, string text, MessageSegmentKind textKind, MemoryKind? kind, IReadOnlyList<string>? keywords, CancellationToken cancellationToken) =>
        inner.ChangeItemAsync(ownerId, itemId, text, textKind, kind, keywords, cancellationToken);

    public Task<MemoryOutcome> WithdrawItemAsync(int ownerId, Guid itemId, CancellationToken cancellationToken) =>
        inner.WithdrawItemAsync(ownerId, itemId, cancellationToken);

    public Task<MemoryOutcome> DeleteItemAsync(int ownerId, Guid itemId, CancellationToken cancellationToken) =>
        inner.DeleteItemAsync(ownerId, itemId, cancellationToken);

    public Task<MemoryOutcome> DeleteCandidateAsync(int ownerId, Guid candidateId, CancellationToken cancellationToken) =>
        inner.DeleteCandidateAsync(ownerId, candidateId, cancellationToken);

    public Task<MemoryOverview> OverviewAsync(int ownerId, CancellationToken cancellationToken) => inner.OverviewAsync(ownerId, cancellationToken);

    public Task<MemoryCurrent> CurrentAsync(
        int ownerId, IReadOnlyCollection<Guid> candidateIds, IReadOnlyCollection<Guid> itemIds, Guid? doseConversationId, CancellationToken cancellationToken) =>
        inner.CurrentAsync(ownerId, candidateIds, itemIds, doseConversationId, cancellationToken);
}
