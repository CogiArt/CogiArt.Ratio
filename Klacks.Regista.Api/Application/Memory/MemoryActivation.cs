// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Regista.Api.Domain.Memory;

namespace Klacks.Regista.Api.Application.Memory;

/// <summary>
/// The owner's act that makes an item active: the owner's click on a candidate (with its id and decision) or the owner's explicit
/// command in their own speech (no candidate).
/// </summary>
/// <param name="OwnerId">The owner</param>
/// <param name="Kind">Preference or rule</param>
/// <param name="Text">The sentence to store (English from the pass, or exactly as the owner wrote it)</param>
/// <param name="OriginQuote">The owner's original sentence</param>
/// <param name="Origin">How the item came to be</param>
/// <param name="CandidateId">The candidate the owner answered, or null for a command</param>
/// <param name="CandidateDecision">Accepted or Changed when a candidate is answered</param>
/// <param name="ReplacesItemId">The active item this one replaces (it is withdrawn), or null</param>
public sealed record MemoryActivation(
    int OwnerId, MemoryKind Kind, string Text, string OriginQuote, MemoryItemOrigin Origin, Guid? CandidateId,
    MemoryCandidateStatus? CandidateDecision, Guid? ReplacesItemId);
