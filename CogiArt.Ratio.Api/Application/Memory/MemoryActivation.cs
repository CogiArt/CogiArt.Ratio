// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Domain.Memory;

namespace CogiArt.Ratio.Api.Application.Memory;

/// <summary>
/// The owner's act that makes an item active: the owner's click on a candidate (with its id and decision) on a guess or on a supposed habit, or the owner's explicit
/// command in their own speech (no candidate, or the waiting candidate the command repeats, which is accepted with it).
/// </summary>
/// <param name="OwnerId">The owner</param>
/// <param name="Kind">Preference, rule, project or decision</param>
/// <param name="Text">The sentence to store: from the pass (a fact about the owner in the owner's language, else English) or
/// exactly as the owner wrote it</param>
/// <param name="OriginQuote">The owner's original sentence</param>
/// <param name="Origin">How the item came to be</param>
/// <param name="CandidateId">The candidate the owner answered or the waiting candidate a command repeats, or null</param>
/// <param name="CandidateDecision">Accepted or Changed when a candidate is answered, Accepted when a command repeats it</param>
/// <param name="ReplacesItemId">The active item this one replaces (it is withdrawn), or null</param>
/// <param name="Keywords">The keywords of an anchored kind (cleaned by the store, one to eight), empty for preferences and rules</param>
/// <param name="GuessId">The shown guess the owner said yes to; it is removed in the same save, and a gone one is not found</param>
/// <param name="HabitId">The shown supposed habit the owner said yes to, treated like a guess</param>
public sealed record MemoryActivation(
    int OwnerId, MemoryKind Kind, string Text, string OriginQuote, MemoryItemOrigin Origin, Guid? CandidateId,
    MemoryCandidateStatus? CandidateDecision, Guid? ReplacesItemId,
    IReadOnlyList<string> Keywords, Guid? GuessId = null, Guid? HabitId = null);
