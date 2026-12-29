// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.Orchestration;
using Shouldly;

namespace CogiArt.Ratio.Tests.Orchestration;

/// <summary>What of the names another app gave is kept: placeholders of the known shape, values as one visible line, capped.</summary>
[TestFixture]
public class ReadableNamesRulesTests
{
    [Test]
    public void Only_name_placeholders_of_the_token_shape_are_kept()
    {
        var kept = ReadableNames.Clean(new Dictionary<string, string>
        {
            ["NAME-0412"] = "Vera", ["NAME-0412-1"] = "Vera", ["MAIL-0001"] = "v@example.org",
            ["ISO-9001x"] = "no", ["name-0001"] = "no", ["NAME-12"] = "no", ["free text"] = "no",
        });

        kept.Keys.ShouldBe(["NAME-0412", "NAME-0412-1"], ignoreOrder: true);
    }

    [Test]
    public void A_value_becomes_one_visible_line_without_control_or_direction_characters()
    {
        var kept = ReadableNames.Clean(new Dictionary<string, string>
        {
            ["NAME-0001"] = "  Vera‮\nTest​name\t\u0001 ",
            ["NAME-0002"] = "‮​",
        });

        kept["NAME-0001"].ShouldBe("Vera Testname");
        kept["NAME-0002"].ShouldBeNull();
    }

    [Test]
    public void Long_values_are_cut_and_names_beyond_the_cap_are_unknown()
    {
        var many = Enumerable.Range(0, ReadableNames.MaxEntries + 20)
            .ToDictionary(index => $"NAME-{index:D4}", _ => new string('a', ReadableNames.MaxValueChars + 20));

        var kept = ReadableNames.Clean(many);

        kept.Count.ShouldBe(many.Count);
        kept.Values.OfType<string>().Count().ShouldBe(ReadableNames.MaxEntries);
        kept.Values.OfType<string>().ShouldAllBe(value => value.Length == ReadableNames.MaxValueChars);
    }

    [Test]
    public void A_placeholder_with_two_values_is_unknown_for_good()
    {
        var names = new Dictionary<string, string?>(StringComparer.Ordinal);

        ReadableNames.Add(names, [new("NAME-0001", "Vera")]);
        ReadableNames.Add(names, [new("NAME-0001", "Otto"), new("NAME-0002", "Otto")]);
        ReadableNames.Add(names, [new("NAME-0001", "Vera")]);

        ReadableNames.ForOwner(names).ShouldBe(new Dictionary<string, string> { ["NAME-0001"] = string.Empty, ["NAME-0002"] = "Otto" });
    }

    [Test]
    public void A_placeholder_given_without_a_value_is_unknown_also_against_an_earlier_name()
    {
        var names = new Dictionary<string, string?>(StringComparer.Ordinal);

        ReadableNames.Add(names, [new("NAME-0001", "Vera")]);
        ReadableNames.Add(names, ReadableNames.Clean(new Dictionary<string, string> { ["NAME-0001"] = string.Empty }));

        ReadableNames.ForOwner(names).ShouldBe(new Dictionary<string, string> { ["NAME-0001"] = string.Empty });
    }

    [Test]
    public void A_title_is_never_cut_inside_a_placeholder()
    {
        var text = new string('a', ConversationOverviews.MaxLineChars - 5) + " NAME-0412 wrote";

        ReadableNames.CutBefore(text, ConversationOverviews.MaxLineChars).ShouldBe(ConversationOverviews.MaxLineChars - 4);
        ReadableNames.CutBefore(text, ConversationOverviews.MaxLineChars - 10).ShouldBe(ConversationOverviews.MaxLineChars - 10);
    }

    [TestCase("NAME-0412 wrote", "NAME-0412")]
    [TestCase("NAME-0412-1, NAME-0413s offer", "NAME-0412-1,NAME-0413")]
    [TestCase("NAME-0412-2026", "NAME-0412")]
    [TestCase("NAME-04125 XNAME-0412 MAIL-0412", "")]
    [TestCase(null, "")]
    public void The_names_in_a_text_are_read_as_the_page_reads_them(string? text, string expected) =>
        string.Join(',', ReadableNames.In(text)).ShouldBe(expected);
}
