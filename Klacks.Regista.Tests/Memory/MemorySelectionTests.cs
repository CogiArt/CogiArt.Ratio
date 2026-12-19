// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Regista.Api.Application.Memory;
using Klacks.Regista.Api.Application.Orchestration;
using Klacks.Regista.Api.Domain.Memory;
using Shouldly;

namespace Klacks.Regista.Tests.Memory;

/// <summary>
/// The keyword selection (design 7): only anchored items, only the owner's speech, ranked by newest hit, then rarity weight, then change date.
/// </summary>
[TestFixture]
public class MemorySelectionTests
{
    private const string Atlas = "Atlas";
    private const string Customer = "Kunde";
    private const string Borealis = "Borealis";
    private const int DefaultMax = 6;
    private const int SevenItems = 7;
    private const int WideMax = 10;
    private static readonly DateTime BaseDate = new(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);

    private static MemoryItem Item(MemoryKind kind, string text, DateTime changed, params string[] keywords) => new()
    {
        Id = Guid.NewGuid(),
        Kind = kind,
        Text = text,
        Keywords = [.. keywords],
        ChangedUtc = changed,
        CreatedUtc = changed,
    };

    private static IReadOnlyList<IReadOnlyList<MessageSegment>> Speech(params string[] messages) =>
        messages.Select(message => (IReadOnlyList<MessageSegment>)[new MessageSegment(MessageSegmentKind.Speech, message)]).ToList();

    [Test]
    public void Selects_only_anchored_items_whose_keywords_occur_in_speech()
    {
        var project = Item(MemoryKind.Project, "p", BaseDate, Atlas);
        var preference = Item(MemoryKind.Preference, "q", BaseDate, Atlas);

        var result = MemorySelection.Select([project, preference], Speech("Wie steht es um Atlas?"), DefaultMax);

        result.Matches.Select(match => match.Item).ShouldBe([project]);
        result.Matches[0].MatchedKeywords.ShouldBe([Atlas]);
    }

    [Test]
    public void Pasted_and_unclassified_text_never_select()
    {
        var project = Item(MemoryKind.Project, "p", BaseDate, Atlas);
        IReadOnlyList<IReadOnlyList<MessageSegment>> messages =
        [
            [new MessageSegment(MessageSegmentKind.Pasted, "Atlas"), new MessageSegment(MessageSegmentKind.Unclassified, "Atlas")],
        ];

        MemorySelection.Select([project], messages, DefaultMax).Matches.ShouldBeEmpty();
    }

    [Test]
    public void Earlier_speech_of_the_conversation_selects()
    {
        var project = Item(MemoryKind.Project, "p", BaseDate, Atlas, "Abgabe");

        var result = MemorySelection.Select([project], Speech("Zu Atlas bitte", "und die Wolke?"), DefaultMax);

        result.Matches.Count.ShouldBe(1);
        result.Matches[0].InNewest.ShouldBeFalse();
    }

    [Test]
    public void A_rare_keyword_outweighs_a_shared_one()
    {
        var withAtlas = Item(MemoryKind.Project, "a", BaseDate, Customer, Atlas);
        var sharedOne = Item(MemoryKind.Project, "b", BaseDate, Customer);
        var sharedTwo = Item(MemoryKind.Decision, "c", BaseDate, Customer);
        var other = Item(MemoryKind.Project, "d", BaseDate, Borealis);

        var result = MemorySelection.Select([sharedOne, other, withAtlas, sharedTwo], Speech("Kunde Atlas"), DefaultMax);

        result.Matches[0].Item.ShouldBe(withAtlas);
        result.Matches[0].Weight.ShouldBe(1d / 3 + 1, 1e-9);
        result.Matches.Skip(1).Select(match => match.Item).ShouldBe([sharedOne, sharedTwo], ignoreOrder: true);
        result.Matches.ShouldNotContain(match => match.Item == other);
    }

    [Test]
    public void Ranks_newest_hits_first_then_weight_then_most_recent_change()
    {
        var earlierOnly = Item(MemoryKind.Project, "A", BaseDate, Atlas);
        var newestB = Item(MemoryKind.Project, "B", BaseDate, Customer);
        var newestC = Item(MemoryKind.Project, "C", BaseDate.AddDays(1), Customer);

        var result = MemorySelection.Select([earlierOnly, newestB, newestC], Speech("Atlas", "Kunde"), DefaultMax);

        result.Matches.Select(match => match.Item).ShouldBe([newestC, newestB, earlierOnly]);
    }

    [Test]
    public void Counts_distinct_keywords_not_occurrences()
    {
        var project = Item(MemoryKind.Project, "p", BaseDate, Atlas);

        MemorySelection.Select([project], Speech("Atlas Atlas Atlas"), DefaultMax).Matches[0].Weight.ShouldBe(1d, 1e-9);
    }

    [Test]
    public void Caps_at_max_items_and_reports_capped()
    {
        var items = Enumerable.Range(0, SevenItems).Select(index => Item(MemoryKind.Project, "p" + index, BaseDate.AddMinutes(index), Atlas)).ToList();

        var capped = MemorySelection.Select(items, Speech(Atlas), DefaultMax);
        var wide = MemorySelection.Select(items, Speech(Atlas), WideMax);

        capped.Matches.Count.ShouldBe(DefaultMax);
        capped.Capped.ShouldBeTrue();
        wide.Matches.Count.ShouldBe(SevenItems);
        wide.Capped.ShouldBeFalse();
    }

    [Test]
    public void Exactly_max_matches_are_not_capped()
    {
        var items = Enumerable.Range(0, DefaultMax).Select(index => Item(MemoryKind.Project, "p" + index, BaseDate.AddMinutes(index), Atlas)).ToList();

        var result = MemorySelection.Select(items, Speech(Atlas), DefaultMax);

        result.Matches.Count.ShouldBe(DefaultMax);
        result.Capped.ShouldBeFalse();
    }

    [Test]
    public void No_messages_select_nothing()
    {
        var result = MemorySelection.Select([Item(MemoryKind.Project, "p", BaseDate, Atlas)], [], DefaultMax);

        result.Matches.ShouldBeEmpty();
        result.Capped.ShouldBeFalse();
    }

    [TestCase(true)]
    [TestCase(false)]
    public void Equal_weight_sums_built_in_a_different_order_are_a_tie_that_the_change_date_decides(bool newerHasForwardOrder)
    {
        const string Three = "alpha";
        const string Four = "bravo";
        const string Five = "gamma";
        var older = BaseDate;
        var newer = BaseDate.AddDays(1);
        var forward = Item(MemoryKind.Project, "forward", newerHasForwardOrder ? newer : older, Three, Four, Five);
        var backward = Item(MemoryKind.Project, "backward", newerHasForwardOrder ? older : newer, Five, Four, Three);
        var fillers = new[] { Three, Four, Four, Five, Five, Five }.Select((keyword, index) => Item(MemoryKind.Project, $"filler{index}", BaseDate, keyword));

        var result = MemorySelection.Select([forward, backward, .. fillers], Speech("alpha bravo gamma"), WideMax);

        result.Matches[0].Item.ChangedUtc.ShouldBe(newer);
        result.Matches[1].Item.ChangedUtc.ShouldBe(older);
    }

    [Test]
    public void Consecutive_speech_segments_of_one_message_form_one_text()
    {
        var project = Item(MemoryKind.Project, "p", BaseDate, "Spitex Zürich");
        IReadOnlyList<IReadOnlyList<MessageSegment>> messages =
        [
            [new MessageSegment(MessageSegmentKind.Speech, "Spitex"), new MessageSegment(MessageSegmentKind.Speech, "Zürich")],
        ];

        MemorySelection.Select([project], messages, DefaultMax).Matches.Count.ShouldBe(1);
    }

    [Test]
    public void A_pasted_segment_between_speech_segments_keeps_them_apart()
    {
        var project = Item(MemoryKind.Project, "p", BaseDate, "Spitex Zürich");
        IReadOnlyList<IReadOnlyList<MessageSegment>> messages =
        [
            [
                new MessageSegment(MessageSegmentKind.Speech, "Spitex"),
                new MessageSegment(MessageSegmentKind.Pasted, "x"),
                new MessageSegment(MessageSegmentKind.Speech, "Zürich"),
            ],
        ];

        MemorySelection.Select([project], messages, DefaultMax).Matches.ShouldBeEmpty();
    }

    [Test]
    public void Speech_of_different_messages_is_never_joined()
    {
        var project = Item(MemoryKind.Project, "p", BaseDate, "Spitex Zürich");

        MemorySelection.Select([project], Speech("Spitex", "Zürich"), DefaultMax).Matches.ShouldBeEmpty();
    }
}
