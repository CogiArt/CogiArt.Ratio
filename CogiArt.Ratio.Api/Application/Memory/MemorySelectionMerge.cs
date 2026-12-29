// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Api.Domain.Memory;

namespace CogiArt.Ratio.Api.Application.Memory;

/// <summary>
/// Joins the keyword matches with two ranked lists of meaning hits into the offer of a run. Only active projects and decisions not
/// of pasted text can be offered; preferences and rules are always in the prompt anyway. The closest are taken without a cut-off:
/// the first places from the first list, a few more from the second, the rest again from the first. The result is the keyword
/// matches in the offer, then a few keyword matches outside it, then the rest of the offer by similarity, so that a full block
/// drops the farthest first. Without a hit, or while too many items that could be offered have no vector, the result is the
/// keyword selection alone. Pure.
/// </summary>
public static class MemorySelectionMerge
{
    /// <param name="allKeywordMatches">Every keyword match, ranked</param>
    /// <param name="first">The hits of the first search; an item missing here has no vector</param>
    /// <param name="second">The hits of the second search, empty without one</param>
    /// <param name="activeItems">The owner's active items</param>
    /// <param name="keywordOnlyMaxItems">The most items when only the keywords select</param>
    public static MemorySelectionResult WithMeaning(
        MemorySelectionResult allKeywordMatches, IReadOnlyList<MemoryVectorHit> first, IReadOnlyList<MemoryVectorHit> second,
        IReadOnlyList<MemoryItem> activeItems, int keywordOnlyMaxItems)
    {
        var offerable = Offerable(activeItems);
        var nearest = Ranked(first, offerable);
        var keywords = allKeywordMatches.Matches;
        if (!Counts(offerable.Count, nearest.Count))
        {
            return new MemorySelectionResult(keywords.Take(keywordOnlyMaxItems).ToList(), keywords.Count > keywordOnlyMaxItems);
        }

        var offer = Offer(nearest, Ranked(second, offerable));
        var offered = offer.Select(hit => hit.ItemId).ToHashSet();
        var named = keywords.Where(match => offered.Contains(match.Item.Id)).ToList();
        var outside = keywords.Where(match => !offered.Contains(match.Item.Id)).ToList();
        var chosen = named.Select(match => match.Item.Id).ToHashSet();
        var byMeaning = offer
            .Where(hit => !chosen.Contains(hit.ItemId))
            .OrderByDescending(hit => hit.Similarity).ThenBy(hit => hit.ItemId)
            .Select(hit => new MemorySelectionMatch(offerable[hit.ItemId], false, hit.Similarity, [], ByMeaning: true));
        var matches = named.Concat(outside.Take(MemoryMeaningLimits.KeywordExtraMaxItems)).Concat(byMeaning).ToList();
        return new MemorySelectionResult(matches, outside.Count > MemoryMeaningLimits.KeywordExtraMaxItems);
    }

    /// <summary>The items that can be offered by meaning: active projects and decisions not of pasted text.</summary>
    /// <param name="activeItems">The owner's active items</param>
    public static IReadOnlyDictionary<Guid, MemoryItem> Offerable(IReadOnlyList<MemoryItem> activeItems) =>
        activeItems.Where(item => MemoryKinds.IsAnchored(item.Kind) && !MemoryOrigins.IsPasted(item.Origin))
            .ToDictionary(item => item.Id);

    /// <summary>Whether <see cref="WithMeaning"/> takes the meaning hits at all, or the keywords alone.</summary>
    /// <param name="first">The hits of the first search</param>
    /// <param name="activeItems">The owner's active items</param>
    public static bool UsesMeaning(IReadOnlyList<MemoryVectorHit> first, IReadOnlyList<MemoryItem> activeItems)
    {
        var offerable = Offerable(activeItems);
        return Counts(offerable.Count, Ranked(first, offerable).Count);
    }

    private static bool Counts(int offerable, int hit) => hit > 0 && offerable - hit <= MemoryMeaningLimits.OfferMaxItems;

    private static List<MemoryVectorHit> Ranked(IReadOnlyList<MemoryVectorHit> hits, IReadOnlyDictionary<Guid, MemoryItem> offerable) =>
        hits.Where(hit => offerable.ContainsKey(hit.ItemId))
            .OrderByDescending(hit => hit.Similarity).ThenBy(hit => hit.ItemId)
            .DistinctBy(hit => hit.ItemId)
            .ToList();

    private static List<MemoryVectorHit> Offer(IReadOnlyList<MemoryVectorHit> first, IReadOnlyList<MemoryVectorHit> second)
    {
        var ofFirst = first.ToDictionary(hit => hit.ItemId);
        var fromFirst = first.Take(MemoryMeaningLimits.OfferFromNewestAlone).ToList();
        var taken = fromFirst.Select(hit => hit.ItemId).ToHashSet();
        var fromSecond = second.Where(hit => !taken.Contains(hit.ItemId))
            .Take(MemoryMeaningLimits.OfferMaxItems - MemoryMeaningLimits.OfferFromNewestAlone)
            .Select(hit => ofFirst.GetValueOrDefault(hit.ItemId, hit));
        return fromFirst.Concat(fromSecond).Concat(first.Skip(MemoryMeaningLimits.OfferFromNewestAlone))
            .DistinctBy(hit => hit.ItemId)
            .Take(MemoryMeaningLimits.OfferMaxItems)
            .ToList();
    }
}
