// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.Memory;
using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Api.Domain.Memory;
using Shouldly;

namespace CogiArt.Ratio.Tests.Memory;

/// <summary>
/// The selected prompt block (design 8): heading, one line per item with kind, text, source date and quote; caps of the quote and of the lines.
/// </summary>
[TestFixture]
public class MemorySelectedBlockTests
{
    private const int LongTextChars = 300;
    private const int LongQuoteChars = 500;
    private const int SixLines = 6;
    private const int ThirteenLines = 13;
    private const int FiveLongLinesFit = 4;
    private static readonly DateTime Created = new(2026, 12, 19, 10, 0, 0, DateTimeKind.Utc);

    private static MemorySelectionMatch Match(MemoryKind kind, string text, string quote, MemoryItemOrigin origin = MemoryItemOrigin.OwnerCommand) =>
        new(new MemoryItem { Id = Guid.NewGuid(), Kind = kind, Text = text, OriginQuote = quote, Origin = origin, CreatedUtc = Created }, true, 1d, ["k"]);

    [Test]
    public void The_source_date_is_the_day_in_the_owners_zone()
    {
        var match = Match(MemoryKind.Project, "T", "quote");
        match.Item.CreatedUtc = new DateTime(2026, 12, 30, 23, 30, 0, DateTimeKind.Utc);
        var zone = TimeZoneInfo.CreateCustomTimeZone("plus-one", TimeSpan.FromHours(1), null, null);

        MemorySelectedBlock.Build([match], MemoryLimits.SelectedBlockMaxChars, zone).Text.ShouldContain("on 2026-12-31:");
    }

    [Test]
    public void Empty_without_matches()
    {
        var result = MemorySelectedBlock.Build([], MemoryLimits.SelectedBlockMaxChars);

        result.Text.ShouldBeEmpty();
        result.Included.ShouldBeEmpty();
        result.Capped.ShouldBeFalse();
    }

    [Test]
    public void Shows_kind_text_date_and_quote_on_one_line()
    {
        var result = MemorySelectedBlock.Build([Match(MemoryKind.Decision, "No post", "never by\npost")], MemoryLimits.SelectedBlockMaxChars);

        result.Text.ShouldContain("- Decision: No post (source: the owner on 2026-12-19: \"never by post\")\n");
        result.Text.ShouldStartWith(MemoryTexts.SelectedBlockHeading);
    }

    [Test]
    public void Marks_an_item_of_pasted_origin()
    {
        var result = MemorySelectedBlock.Build([Match(MemoryKind.Project, "T", "quote", MemoryItemOrigin.PastedByCommand)], MemoryLimits.SelectedBlockMaxChars);

        result.Text.ShouldContain("(source: pasted by the owner on 2026-12-19: \"quote\")");
    }

    [Test]
    public void The_heading_says_the_newer_entry_applies()
    {
        MemoryTexts.SelectedBlockHeading.ShouldContain("A newer entry replaces an older one only when it clearly does; otherwise ask briefly.");
    }

    [Test]
    public void Cuts_a_long_quote_to_the_cap_with_an_ellipsis()
    {
        var match = Match(MemoryKind.Project, "T", new string('q', LongQuoteChars));

        var result = MemorySelectedBlock.Build([match], MemoryLimits.SelectedBlockMaxChars);

        result.Text.ShouldContain("\"" + new string('q', MemoryLimits.SourceQuoteMaxChars) + MemoryTexts.QuoteEllipsis + "\"");
        match.Item.OriginQuote.Length.ShouldBe(LongQuoteChars);
    }

    [Test]
    public void Six_longest_lines_fit_within_the_real_cap()
    {
        var matches = Enumerable.Range(0, SixLines)
            .Select(_ => Match(MemoryKind.Decision, new string('t', LongTextChars), new string('q', LongQuoteChars), MemoryItemOrigin.PastedByCommand)).ToList();

        var result = MemorySelectedBlock.Build(matches, MemoryLimits.SelectedBlockMaxChars);

        result.Included.Count.ShouldBe(SixLines);
        result.Capped.ShouldBeFalse();
    }

    [Test]
    public void Thirteen_longest_lines_fit_within_the_real_cap()
    {
        var matches = Enumerable.Range(0, ThirteenLines)
            .Select(_ => Match(MemoryKind.Decision, new string('t', LongTextChars), new string('q', LongQuoteChars), MemoryItemOrigin.PastedByCommand)).ToList();

        var result = MemorySelectedBlock.Build(matches, MemoryLimits.OfferBlockMaxChars);

        result.Included.Count.ShouldBe(MemoryMeaningLimits.OfferMaxItems + MemoryMeaningLimits.KeywordExtraMaxItems);
        result.Capped.ShouldBeFalse();
    }

    [Test]
    public void A_cap_too_small_drops_the_farthest_meaning_items_first()
    {
        var items = Enumerable.Range(0, 3)
            .Select(_ => Match(MemoryKind.Project, "same length", "quote").Item).ToList();
        var hits = items.Select((item, index) => new MemoryVectorHit(item.Id, 0.9 - index / 10.0)).ToList();
        var byKeyword = new MemorySelectionResult([new MemorySelectionMatch(items[2], true, 1d, ["k"])], false);
        var matches = MemorySelectionMerge.WithMeaning(byKeyword, hits, [], items, MemoryLimits.SelectedMaxItems).Matches;
        var line = MemorySelectedBlock.Build([matches[0]], MemoryLimits.OfferBlockMaxChars).Text.Length - MemoryTexts.SelectedBlockHeading.Length - 1;

        var result = MemorySelectedBlock.Build(matches, line * 2);

        result.Included.Select(match => match.Item.Id).ShouldBe([items[2].Id, items[0].Id]);
        result.Capped.ShouldBeTrue();
    }

    [Test]
    public void Six_full_lines_of_supplementary_plane_quotes_fit_because_the_cap_counts_runes()
    {
        var astralQuote = string.Concat(Enumerable.Repeat(char.ConvertFromUtf32(0x1F600), LongQuoteChars));
        var matches = Enumerable.Range(0, SixLines)
            .Select(_ => Match(MemoryKind.Decision, new string('t', LongTextChars), astralQuote, MemoryItemOrigin.PastedByCommand)).ToList();

        var result = MemorySelectedBlock.Build(matches, MemoryLimits.SelectedBlockMaxChars);

        result.Included.Count.ShouldBe(SixLines);
        result.Capped.ShouldBeFalse();
    }

    [Test]
    public void Skips_a_line_over_the_character_cap_and_keeps_a_smaller_one()
    {
        var longMatches = Enumerable.Range(0, FiveLongLinesFit + 1)
            .Select(_ => Match(MemoryKind.Decision, new string('t', LongTextChars), new string('q', LongQuoteChars), MemoryItemOrigin.PastedByCommand)).ToList();
        var lineLength = MemorySelectedBlock.Build([longMatches[0]], MemoryLimits.SelectedBlockMaxChars).Text.Length - MemoryTexts.SelectedBlockHeading.Length - 1;
        var small = Match(MemoryKind.Project, "s", "quote");

        var result = MemorySelectedBlock.Build([.. longMatches, small], lineLength * FiveLongLinesFit + lineLength / 2);

        result.Included.Count.ShouldBe(FiveLongLinesFit + 1);
        result.Included[^1].ShouldBe(small);
        result.Capped.ShouldBeTrue();
    }

    [Test]
    public void The_quote_is_cut_at_a_rune_boundary_and_the_stored_quote_stays_whole()
    {
        var astral = char.ConvertFromUtf32(0x1F600);
        var quote = new string('a', MemoryLimits.SourceQuoteMaxChars - 1) + astral + "tail";
        var match = Match(MemoryKind.Decision, "No post", quote);

        var text = MemorySelectedBlock.Build([match], MemoryLimits.SelectedBlockMaxChars).Text;

        var shown = text[(text.IndexOf('"') + 1)..text.LastIndexOf('"')];
        shown.ShouldBe(new string('a', MemoryLimits.SourceQuoteMaxChars - 1) + astral + MemoryTexts.QuoteEllipsis);
        shown.ToCharArray().Count(char.IsSurrogate).ShouldBe(2);
        match.Item.OriginQuote.ShouldBe(quote);
    }

    [Test]
    [TestCase("\U0001F468\u200D\U0001F469\u200D\U0001F467", 198, "")]
    [TestCase("\U0001F1E8\U0001F1ED", 199, "")]
    [TestCase("e\u0301", 199, "")]
    [TestCase("e\u0301", 198, "e\u0301")]
    [TestCase("\U0001F468\u200D\U0001F469\u200D\U0001F467", 195, "\U0001F468\u200D\U0001F469\u200D\U0001F467")]
    public void The_quote_is_cut_at_a_text_element_boundary_and_the_stored_quote_stays_whole(string element, int leadingChars, string keptElement)
    {
        var quote = new string('a', leadingChars) + element + "tail";
        var match = Match(MemoryKind.Decision, "No post", quote);

        var text = MemorySelectedBlock.Build([match], MemoryLimits.SelectedBlockMaxChars).Text;

        var shown = text[(text.IndexOf('"') + 1)..text.LastIndexOf('"')];
        shown.ShouldBe(new string('a', leadingChars) + keptElement + MemoryTexts.QuoteEllipsis);
        MemoryRunes.Count(shown[..^MemoryTexts.QuoteEllipsis.Length]).ShouldBeLessThanOrEqualTo(MemoryLimits.SourceQuoteMaxChars);
        match.Item.OriginQuote.ShouldBe(quote);
    }
}
