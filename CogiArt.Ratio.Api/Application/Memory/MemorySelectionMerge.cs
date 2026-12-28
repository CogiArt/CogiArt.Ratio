// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Api.Domain.Memory;

namespace CogiArt.Ratio.Api.Application.Memory;

/// <summary>
/// Adds the meaning hits to the keyword selection. The keyword matches stay as they are and come first, so none is ever pushed out;
/// meaning only fills the places left, closest first, at most <see cref="MemoryMeaningLimits.MaxItems"/>, from the cut-off up, and only
/// with active project or decision items (preferences and rules are always in the prompt anyway), never one of pasted text: that one
/// comes only by keyword. Pure.
/// </summary>
public static class MemorySelectionMerge
{
    /// <param name="byKeyword">The keyword selection</param>
    /// <param name="hits">The hits of the meaning search</param>
    /// <param name="activeItems">The owner's active items</param>
    /// <param name="maxItems">The most items in all</param>
    public static MemorySelectionResult WithMeaning(
        MemorySelectionResult byKeyword, IReadOnlyList<MemoryVectorHit> hits, IReadOnlyList<MemoryItem> activeItems, int maxItems)
    {
        var chosen = byKeyword.Matches.Select(match => match.Item.Id).ToHashSet();
        var candidates = activeItems.Where(item => MemoryKinds.IsAnchored(item.Kind) && !MemoryOrigins.IsPasted(item.Origin) && !chosen.Contains(item.Id))
            .ToDictionary(item => item.Id);
        var free = Math.Max(0, Math.Min(MemoryMeaningLimits.MaxItems, maxItems - byKeyword.Matches.Count));
        var byMeaning = hits
            .Where(hit => hit.Similarity >= MemoryMeaningLimits.MinSimilarity && candidates.ContainsKey(hit.ItemId))
            .OrderByDescending(hit => hit.Similarity).ThenBy(hit => hit.ItemId)
            .Take(free)
            .Select(hit => new MemorySelectionMatch(candidates[hit.ItemId], false, hit.Similarity, [], ByMeaning: true));
        return byKeyword with { Matches = byKeyword.Matches.Concat(byMeaning).ToList() };
    }
}
