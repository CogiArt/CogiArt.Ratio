// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.Memory;
using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Api.Domain.Memory;
using Shouldly;

namespace CogiArt.Ratio.Tests.Memory;

/// <summary>
/// The offer of projects and decisions by meaning: the closest ones without a cut-off, first from the search with the newest message
/// and then from the second one, plus a few keyword hits outside it; without enough vectors or hits the keyword selection stays.
/// </summary>
[TestFixture]
public class MemorySelectionMergeTests
{
    private const int KeywordOnlyMax = MemoryLimits.SelectedMaxItems;

    [Test]
    public void The_ten_closest_are_offered_without_a_threshold()
    {
        var items = Items(12);
        var hits = items.Select((item, index) => new MemoryVectorHit(item.Id, 0.5 - index / 10.0)).ToList();

        var result = Merge([], hits.AsEnumerable().Reverse().ToList(), [], items);

        Ids(result).ShouldBe(items.Take(MemoryMeaningLimits.OfferMaxItems).Select(item => item.Id));
        result.Matches.ShouldAllBe(match => match.ByMeaning && match.MatchedKeywords.Count == 0);
        result.Matches[^1].Weight.ShouldBe(hits[9].Similarity);
        result.Capped.ShouldBeFalse();
    }

    [Test]
    public void Equal_similarity_is_ordered_by_id()
    {
        var items = Items(12);

        var result = Merge([], items.Select(item => new MemoryVectorHit(item.Id, 0.5)).ToList(), [], items);

        Ids(result).ShouldBe(items.Select(item => item.Id).Order().Take(MemoryMeaningLimits.OfferMaxItems));
    }

    [Test]
    public void Keyword_hits_outside_the_offer_are_added_at_most_three()
    {
        var offered = Items(10);
        var named = Items(5);

        var result = Merge(named, [.. Falling(offered), .. Falling(named, -0.5)], [], [.. offered, .. named]);

        Ids(result).Take(3).ShouldBe(named.Take(MemoryMeaningLimits.KeywordExtraMaxItems).Select(item => item.Id));
        result.Matches.Count.ShouldBe(13);
        result.Capped.ShouldBeTrue();
    }

    [Test]
    public void Keyword_hits_outside_do_not_shrink_the_offer()
    {
        var offered = Items(10);
        var named = Items(3);

        var result = Merge(named, [.. Falling(offered), .. Falling(named, -0.5)], [], [.. offered, .. named]);

        result.Matches.Where(match => match.ByMeaning).Select(match => match.Item.Id).ShouldBe(offered.Select(item => item.Id));
    }

    [Test]
    public void Three_keyword_extras_are_not_capped()
    {
        var offered = Items(10);
        var named = Items(3);

        var result = Merge(named, [.. Falling(offered), .. Falling(named, -0.5)], [], [.. offered, .. named]);

        result.Matches.Count.ShouldBe(13);
        result.Capped.ShouldBeFalse();
    }

    [Test]
    public void A_keyword_hit_inside_the_offer_stands_once_and_keeps_its_keywords()
    {
        var items = Items(3);

        var result = Merge([items[2]], Falling(items), [], items);

        Ids(result).ShouldBe([items[2].Id, items[0].Id, items[1].Id]);
        result.Matches[0].ByMeaning.ShouldBeFalse();
        result.Matches[0].MatchedKeywords.ShouldBe(["word"]);
    }

    [Test]
    public void Order_is_keyword_in_offer_then_extras_then_meaning_by_similarity()
    {
        var offered = Items(10);
        var outside = Items(1);

        var result = Merge([outside[0], offered[9], offered[4]], [.. Falling(offered), .. Falling(outside, -0.5)], [], [.. offered, .. outside]);

        Ids(result).ShouldBe(new[] { offered[9], offered[4], outside[0] }.Concat(offered.Where((_, index) => index is not 4 and not 9)).Select(item => item.Id));
    }

    [Test]
    public void Fewer_than_ten_vectors_offer_what_there_is()
    {
        var items = Items(4);

        Ids(Merge([], Falling(items.Take(2).ToList()), [], items)).ShouldBe([items[0].Id, items[1].Id]);
    }

    [Test]
    public void An_item_without_a_vector_enters_only_by_keyword()
    {
        var items = Items(3);

        var result = Merge([items[2]], Falling(items.Take(2).ToList()), [], items);

        Ids(result).ShouldBe([items[2].Id, items[0].Id, items[1].Id]);
        result.Matches[0].ByMeaning.ShouldBeFalse();
    }

    [TestCase(8, true)]
    [TestCase(6, false)]
    public void Without_hits_the_result_is_todays_keyword_selection(int matches, bool capped)
    {
        var items = Items(matches);

        var result = Merge(items, [], [], items);

        Ids(result).ShouldBe(items.Take(KeywordOnlyMax).Select(item => item.Id));
        result.Matches.ShouldAllBe(match => !match.ByMeaning);
        result.Capped.ShouldBe(capped);
    }

    [Test]
    public void Hits_of_unknown_or_inactive_items_only_give_the_keyword_selection()
    {
        var items = Items(2);

        var result = Merge([items[0]], [new(Guid.NewGuid(), 0.9)], [new(Guid.NewGuid(), 0.9)], items);

        Ids(result).ShouldBe([items[0].Id]);
    }

    [Test]
    public void A_second_list_without_a_first_one_gives_the_keyword_selection()
    {
        var items = Items(2);

        Merge([], [], Falling(items), items).Matches.ShouldBeEmpty();
    }

    [Test]
    public void Preferences_and_rules_never_take_a_place_in_the_offer()
    {
        var rules = new List<MemoryItem> { Item(MemoryKind.Rule), Item(MemoryKind.Preference) };
        var items = Items(10);

        var result = Merge([], [.. rules.Select(rule => new MemoryVectorHit(rule.Id, 0.99)), .. Falling(items)], [], [.. rules, .. items]);

        Ids(result).ShouldBe(items.Select(item => item.Id));
    }

    [Test]
    public void Items_of_pasted_origin_are_never_offered()
    {
        var pasted = Items(11);
        pasted.ForEach(item => item.Origin = MemoryItemOrigin.PastedByCommand);
        var items = Items(2);

        var result = Merge([], [new(pasted[0].Id, 0.99), .. Falling(items)], [new(pasted[1].Id, 0.99)], [.. pasted, .. items]);

        Ids(result).ShouldBe(items.Select(item => item.Id));
    }

    [Test]
    public void A_hit_listed_twice_takes_one_place()
    {
        var items = Items(2);

        var result = Merge([], [new(items[0].Id, 0.9), new(items[0].Id, 0.8), new(items[1].Id, 0.1)], [], items);

        Ids(result).ShouldBe([items[0].Id, items[1].Id]);
    }

    [TestCase(10, true)]
    [TestCase(11, false)]
    public void Too_many_items_without_a_vector_give_the_keyword_selection(int withoutVector, bool offered)
    {
        var withVector = Items(2);
        var rest = Items(withoutVector);

        var result = Merge([], Falling(withVector), [], [.. withVector, .. rest]);

        result.Matches.Count.ShouldBe(offered ? 2 : 0);
    }

    [Test]
    public void Seven_come_from_the_newest_message_and_three_from_the_search_with_the_previous_one()
    {
        var items = Items(20);
        var first = Falling(items);
        var second = Falling([items[0], items[15], items[8], items[12], items[19]]);

        var result = Merge([], first, second, items);

        Ids(result).ShouldBe(new[] { 0, 1, 2, 3, 4, 5, 6, 8, 12, 15 }.Select(index => items[index].Id));
        result.Matches.Single(match => match.Item.Id == items[15].Id).Weight.ShouldBe(first[15].Similarity);
    }

    [Test]
    public void Without_a_previous_message_the_first_search_fills_all_ten()
    {
        var items = Items(12);

        Ids(Merge([], Falling(items), [], items)).ShouldBe(items.Take(10).Select(item => item.Id));
    }

    [Test]
    public void A_second_search_that_adds_nothing_changes_nothing()
    {
        var items = Items(12);

        Ids(Merge([], Falling(items), Falling(items.Take(7).ToList()), items)).ShouldBe(items.Take(10).Select(item => item.Id));
    }

    [Test]
    public void A_second_search_that_adds_fewer_than_three_is_filled_from_the_first()
    {
        var items = Items(12);

        Ids(Merge([], Falling(items), Falling([items[11]]), items))
            .ShouldBe(new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8, 11 }.Select(index => items[index].Id));
    }

    [Test]
    public void An_item_found_by_both_searches_stands_once()
    {
        var items = Items(10);

        var result = Merge([], Falling(items), Falling(items.AsEnumerable().Reverse().ToList()), items);

        Ids(result).ShouldBe(items.Select(item => item.Id));
    }

    private static List<Guid> Ids(MemorySelectionResult result) => result.Matches.Select(match => match.Item.Id).ToList();

    private static List<MemoryVectorHit> Falling(IReadOnlyList<MemoryItem> items, double from = 0.9) =>
        items.Select((item, index) => new MemoryVectorHit(item.Id, from - index / 100.0)).ToList();

    private static MemorySelectionResult Merge(
        IReadOnlyList<MemoryItem> byKeyword, IReadOnlyList<MemoryVectorHit> first, IReadOnlyList<MemoryVectorHit> second, IReadOnlyList<MemoryItem> active) =>
        MemorySelectionMerge.WithMeaning(
            new MemorySelectionResult(byKeyword.Select(item => new MemorySelectionMatch(item, true, 1, ["word"])).ToList(), false),
            first, second, active, KeywordOnlyMax);

    private static List<MemoryItem> Items(int count) => Enumerable.Range(0, count).Select(_ => Item()).ToList();

    private static MemoryItem Item(MemoryKind kind = MemoryKind.Project) => new() { Id = Guid.NewGuid(), Kind = kind };
}
