// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Application.Memory;
using CogiArt.Ratio.Api.Domain.Memory;

namespace CogiArt.Ratio.Tests.Memory;

/// <summary>
/// A memory store whose every call fails, as the store does when the database cannot be reached; the run must work on without the
/// items block and say that the memory was not available.
/// </summary>
internal sealed class FailingMemoryStore : IMemoryStore
{
    private const string Unreachable = "The memory database cannot be reached (test).";

    public Task<IReadOnlyList<MemoryItem>> ActiveItemsAsync(int ownerId, CancellationToken cancellationToken) => Fail<IReadOnlyList<MemoryItem>>();

    public Task<IReadOnlyList<MemoryCandidate>> RecentRejectionsAsync(int ownerId, int limit, CancellationToken cancellationToken) =>
        Fail<IReadOnlyList<MemoryCandidate>>();

    public Task<int> CountWaitingAsync(int ownerId, CancellationToken cancellationToken) =>
        Fail<int>();

    public Task<IReadOnlyList<MemoryCandidate>> WaitingCandidatesAsync(int ownerId, CancellationToken cancellationToken) =>
        Fail<IReadOnlyList<MemoryCandidate>>();

    public Task<IReadOnlyList<Guid>> ConversationCandidateIdsAsync(int ownerId, Guid conversationId, CancellationToken cancellationToken) =>
        Fail<IReadOnlyList<Guid>>();

    public Task<MemoryCandidate?> FindWaitingCandidateAsync(int ownerId, Guid candidateId, CancellationToken cancellationToken) =>
        Fail<MemoryCandidate?>();

    public Task<MemoryCandidate?> AddCandidateAsync(MemoryCandidate candidate, CancellationToken cancellationToken) => Fail<MemoryCandidate?>();

    public Task<MemoryCandidate> AskAgainAsync(MemoryCandidate candidate, CancellationToken cancellationToken) => Fail<MemoryCandidate>();

    public Task MarkTypedAsync(int ownerId, Guid candidateId, string quote, CancellationToken cancellationToken) => Fail<bool>();

    public Task<MemoryOffer> OfferAsync(int ownerId, Guid conversationId, IReadOnlyList<Guid> passProposalIds, IReadOnlyList<Guid> commandedIds, CancellationToken cancellationToken) =>
        Fail<MemoryOffer>();

    public Task<MemoryActivationResult> ActivateItemAsync(MemoryActivation activation, CancellationToken cancellationToken) =>
        Fail<MemoryActivationResult>();

    public Task<MemoryOutcome> RejectCandidateAsync(int ownerId, Guid candidateId, CancellationToken cancellationToken) => Fail<MemoryOutcome>();

    public Task<MemoryOutcome> ChangeItemAsync(int ownerId, Guid itemId, string text, MessageSegmentKind textKind, MemoryKind? kind, IReadOnlyList<string>? keywords, CancellationToken cancellationToken) => Fail<MemoryOutcome>();

    public Task<MemoryOutcome> WithdrawItemAsync(int ownerId, Guid itemId, CancellationToken cancellationToken) => Fail<MemoryOutcome>();

    public Task<MemoryOutcome> DeleteItemAsync(int ownerId, Guid itemId, CancellationToken cancellationToken) => Fail<MemoryOutcome>();

    public Task<MemoryOutcome> DeleteCandidateAsync(int ownerId, Guid candidateId, CancellationToken cancellationToken) => Fail<MemoryOutcome>();

    public Task<MemoryOverview> OverviewAsync(int ownerId, CancellationToken cancellationToken) => Fail<MemoryOverview>();

    public Task<MemoryCurrent> CurrentAsync(
        int ownerId, IReadOnlyCollection<Guid> candidateIds, IReadOnlyCollection<Guid> itemIds, Guid? doseConversationId, CancellationToken cancellationToken) =>
        Fail<MemoryCurrent>();

    private static Task<T> Fail<T>() => Task.FromException<T>(new InvalidOperationException(Unreachable));
}
