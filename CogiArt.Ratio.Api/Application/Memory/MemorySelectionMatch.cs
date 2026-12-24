// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Domain.Memory;

namespace CogiArt.Ratio.Api.Application.Memory;

/// <summary>
/// One anchored item selected by the owner's speech, by its keywords or by its meaning.
/// </summary>
/// <param name="Item">The selected item</param>
/// <param name="InNewest">True when a keyword occurs in the speech of the newest message</param>
/// <param name="Weight">The sum of 1/df over the matched keywords (a rare keyword weighs more); the similarity for a meaning hit</param>
/// <param name="MatchedKeywords">The keywords of the item that occurred, as stored</param>
/// <param name="ByMeaning">True when no keyword chose it, its meaning did</param>
public sealed record MemorySelectionMatch(MemoryItem Item, bool InNewest, double Weight, IReadOnlyList<string> MatchedKeywords, bool ByMeaning = false);
