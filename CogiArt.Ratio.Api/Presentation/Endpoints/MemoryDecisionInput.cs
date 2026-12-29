// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Domain.Memory;

namespace CogiArt.Ratio.Api.Presentation.Endpoints;

/// <summary>
/// The body of a candidate decision.
/// </summary>
/// <param name="Decision">Accept, Change or Reject (required)</param>
/// <param name="Text">The owner's text for Change, stored exactly as written</param>
/// <param name="Keywords">For Change: the owner's keywords (replace the candidate's; absent keeps them); a null element is refused</param>
/// <param name="Kind">For Change: the owner's kind (absent keeps the candidate's); an undefined value is a bad body</param>
/// <param name="TextKind">"Speech" when the owner typed or dictated the text; anything else counts as pasted</param>
/// <param name="KeepBoth">For Accept and Change of a card that names an earlier item: that item stays; ignored for Reject</param>
public sealed record MemoryDecisionInput(MemoryCandidateDecision? Decision, string? Text, IReadOnlyList<string?>? Keywords = null, MemoryKind? Kind = null, string? TextKind = null, bool KeepBoth = false);
