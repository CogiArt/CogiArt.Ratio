// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.Memory;
using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Api.Domain.Memory;
using Shouldly;

namespace CogiArt.Ratio.Tests.Memory;

/// <summary>
/// Keyword hits and meaning hits together: keyword hits come first and are never pushed out, meaning only fills free places, at most
/// three of them, from the cut-off up, and only with active project or decision items.
/// </summary>
[TestFixture]
public class MemorySelectionMergeTests
{
    private const double Close = 0.95;

    [Test]
    public void Keyword_hits_are_never_pushed_out_by_closer_meaning_hits()
    {
        var byKeyword = Enumerable.Range(0, MemoryLimits.SelectedMaxItems).Select(_ => Item()).ToList();
        var byMeaning = Item();

        var result = Merge(byKeyword, [new(byMeaning.Id, 1.0)], [.. byKeyword, byMeaning]);

        result.Matches.Select(match => match.Item.Id).ShouldBe(byKeyword.Select(item => item.Id));
    }

    [Test]
    public void Meaning_fills_free_places_closest_first_and_at_most_three()
    {
        var keyword = Item();
        var others = Enumerable.Range(0, 5).Select(_ => Item()).ToList();
        var hits = others.Select((item, index) => new MemoryVectorHit(item.Id, 0.9 + index / 100.0)).ToList();

        var result = Merge([keyword], hits, [keyword, .. others]);

        result.Matches.Select(match => match.Item.Id).ShouldBe([keyword.Id, others[4].Id, others[3].Id, others[2].Id]);
        result.Matches.Select(match => match.ByMeaning).ShouldBe([false, true, true, true]);
    }

    [Test]
    public void Below_the_cut_off_always_on_unknown_and_already_chosen_items_add_nothing()
    {
        var keyword = Item();
        var weak = Item();
        var rule = Item(MemoryKind.Rule);

        var result = Merge(
            [keyword],
            [new(keyword.Id, 1.0), new(rule.Id, Close), new(Guid.NewGuid(), Close), new(weak.Id, MemoryMeaningLimits.MinSimilarity - 0.001)],
            [keyword, weak, rule]);

        result.Matches.Select(match => match.Item.Id).ShouldBe([keyword.Id]);
    }

    [Test]
    public void Meaning_never_picks_an_item_of_pasted_text()
    {
        var pasted = Item();
        pasted.Origin = MemoryItemOrigin.PastedByCommand;

        Merge([], [new(pasted.Id, Close)], [pasted]).Matches.ShouldBeEmpty();
    }

    [Test]
    public void A_hit_at_the_cut_off_counts()
    {
        var item = Item();

        Merge([], [new(item.Id, MemoryMeaningLimits.MinSimilarity)], [item]).Matches.Count.ShouldBe(1);
    }

    private static MemorySelectionResult Merge(
        IReadOnlyList<MemoryItem> byKeyword, IReadOnlyList<MemoryVectorHit> hits, IReadOnlyList<MemoryItem> active) =>
        MemorySelectionMerge.WithMeaning(
            new MemorySelectionResult(byKeyword.Select(item => new MemorySelectionMatch(item, true, 1, ["word"])).ToList(), false),
            hits, active, MemoryLimits.SelectedMaxItems);

    private static MemoryItem Item(MemoryKind kind = MemoryKind.Project) => new() { Id = Guid.NewGuid(), Kind = kind };
}
