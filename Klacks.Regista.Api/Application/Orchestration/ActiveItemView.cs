// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Regista.Api.Domain.Memory;

namespace Klacks.Regista.Api.Application.Orchestration;

/// <summary>
/// An item that was active in a run, so the owner can see why Regista acted as it did: an always-on item (preference, rule) or an item
/// the keyword selection chose for the run (project, decision), with the keywords that chose it.
/// </summary>
/// <param name="Id">The item</param>
/// <param name="Text">Its sentence as it stood in the system prompt</param>
/// <param name="OriginQuote">The owner's original sentence it came from</param>
/// <param name="Kind">The item's kind</param>
/// <param name="MatchedKeywords">The keywords of the item that occur in the owner's speech (empty for an always-on item)</param>
public sealed record ActiveItemView(Guid Id, string Text, string OriginQuote, MemoryKind Kind, IReadOnlyList<string> MatchedKeywords);
