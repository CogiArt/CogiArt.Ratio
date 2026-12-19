// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Regista.Api.Domain.Memory;

namespace Klacks.Regista.Api.Application.Memory;

/// <summary>
/// One anchored item selected by the owner's speech.
/// </summary>
/// <param name="Item">The selected item</param>
/// <param name="InNewest">True when a keyword occurs in the speech of the newest message</param>
/// <param name="Weight">The sum of 1/df over the matched keywords (a rare keyword weighs more)</param>
/// <param name="MatchedKeywords">The keywords of the item that occurred, as stored</param>
public sealed record MemorySelectionMatch(MemoryItem Item, bool InNewest, double Weight, IReadOnlyList<string> MatchedKeywords);
