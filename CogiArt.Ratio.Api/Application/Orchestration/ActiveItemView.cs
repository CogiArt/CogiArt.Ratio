// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Domain.Memory;

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// An item that was active in a run, so the owner can see why Ratio acted as it did: an always-on item (preference, rule) or an item
/// the selection chose for the run (project, decision), with the keywords that chose it or the note that its meaning did.
/// </summary>
/// <param name="Id">The item</param>
/// <param name="Text">Its sentence as it stood in the system prompt</param>
/// <param name="OriginQuote">The owner's original sentence it came from</param>
/// <param name="Kind">The item's kind</param>
/// <param name="MatchedKeywords">The keywords of the item that occur in the owner's speech (empty for an always-on item)</param>
/// <param name="ByMeaning">True for an item chosen by meaning, without a keyword</param>
/// <param name="IsFact">True for a confirmed fact about the owner, sent with every run</param>
public sealed record ActiveItemView(Guid Id, string Text, string OriginQuote, MemoryKind Kind, IReadOnlyList<string> MatchedKeywords, bool ByMeaning = false, bool IsFact = false);
