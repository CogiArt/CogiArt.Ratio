// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Domain.Memory;

namespace CogiArt.Ratio.Api.Application.Memory;

/// <summary>
/// What the store holds now about the candidates and items a run's memory part names: the candidates that still wait for the owner and
/// the items that are still active (their current rows). Everything not listed was decided, expired, withdrawn or deleted since.
/// </summary>
/// <param name="WaitingCandidateIds">The named candidates that still wait</param>
/// <param name="ActiveItems">The named items that are still active, as stored now</param>
/// <param name="UnshownProposals">Waiting proposals of the asked conversation that were never shown as a card (facts not counted)</param>
/// <param name="WaitingInConversation">All waiting candidates of the asked conversation</param>
public sealed record MemoryCurrent(
    IReadOnlyCollection<Guid> WaitingCandidateIds, IReadOnlyList<MemoryItem> ActiveItems, int UnshownProposals = 0, int WaitingInConversation = 0);
