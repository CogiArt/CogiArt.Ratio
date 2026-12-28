// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.Orchestration;
using Shouldly;

namespace CogiArt.Ratio.Tests.Orchestration;

/// <summary>What of the names another app gave is kept: placeholders of the known shape, values as one visible line, capped.</summary>
[TestFixture]
public class ReadableNamesRulesTests
{
    [Test]
    public void Only_placeholders_of_the_token_shape_are_kept_whatever_their_kind()
    {
        var kept = ReadableNames.Clean(new Dictionary<string, string>
        {
            ["NAME-0412"] = "Vera", ["NAME-0412-1"] = "Vera", ["MAIL-0001"] = "v@example.org",
            ["ISO-9001x"] = "no", ["name-0001"] = "no", ["NAME-12"] = "no", ["free text"] = "no",
        });

        kept.Keys.ShouldBe(["NAME-0412", "NAME-0412-1", "MAIL-0001"], ignoreOrder: true);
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
        kept.ShouldNotContainKey("NAME-0002");
    }

    [Test]
    public void Long_values_and_many_entries_are_cut()
    {
        var many = Enumerable.Range(0, ReadableNames.MaxEntries + 20)
            .ToDictionary(index => $"NAME-{index:D4}", _ => new string('a', ReadableNames.MaxValueChars + 20));

        var kept = ReadableNames.Clean(many);

        kept.Count.ShouldBe(ReadableNames.MaxEntries);
        kept.Values.ShouldAllBe(value => value.Length == ReadableNames.MaxValueChars);
    }

    [Test]
    public void A_placeholder_with_two_values_is_unknown_for_good()
    {
        var names = new Dictionary<string, string?>(StringComparer.Ordinal);

        ReadableNames.Add(names, [new("NAME-0001", "Vera")]);
        ReadableNames.Add(names, [new("NAME-0001", "Otto"), new("NAME-0002", "Otto")]);
        ReadableNames.Add(names, [new("NAME-0001", "Vera")]);

        ReadableNames.Known(names).ShouldBe(new Dictionary<string, string> { ["NAME-0002"] = "Otto" });
    }

    [Test]
    public void A_title_is_never_cut_inside_a_placeholder()
    {
        var text = new string('a', ConversationOverviews.MaxLineChars - 5) + " NAME-0412 wrote";

        ReadableNames.CutBefore(text, ConversationOverviews.MaxLineChars).ShouldBe(ConversationOverviews.MaxLineChars - 4);
        ReadableNames.CutBefore(text, ConversationOverviews.MaxLineChars - 10).ShouldBe(ConversationOverviews.MaxLineChars - 10);
    }
}
