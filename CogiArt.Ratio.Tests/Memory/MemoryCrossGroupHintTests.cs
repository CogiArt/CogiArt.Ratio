// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.Memory;
using CogiArt.Ratio.Api.Domain.Memory;
using Shouldly;

namespace CogiArt.Ratio.Tests.Memory;

/// <summary>
/// Across the groups a replacement the model names is kept only when a keyword of at least four characters of the project or decision of
/// the two stands in the text or the quote of the other entry.
/// </summary>
[TestFixture]
public class MemoryCrossGroupHintTests
{
    [TestCase("Meier gets 10 %.", "x", "Meier", true, TestName = "New project, keyword in the old text")]
    [TestCase("Discount is 10 %.", "Meier bekommt 10 %", "Meier", true, TestName = "New project, keyword in the old quote")]
    [TestCase("Huber gets 10 %.", "Huber bekommt 10 %", "Meier", false, TestName = "New project, no shared keyword")]
    [TestCase("The EU office.", "EU Büro", "EU", false, TestName = "New project, two characters are too few")]
    [TestCase("Meiers get 10 %.", "x", "Meier", true, TestName = "New project, the keyword starts a longer word")]
    public void A_new_project_is_matched_against_the_old_always_on_entry(string oldText, string oldQuote, string keyword, bool expected)
    {
        var old = Item(MemoryKind.Preference, oldText, oldQuote);

        MemoryCrossGroupHint.Holds(MemoryKind.Project, [keyword], "new", "new", old).ShouldBe(expected);
    }

    [TestCase("Meier now gets 12 %.", "x", true)]
    [TestCase("Now 12 %.", "der Meier bekommt 12 %", true)]
    [TestCase("Huber now gets 12 %.", "Huber bekommt 12 %", false)]
    public void A_new_rule_or_preference_is_matched_against_the_keywords_of_the_old_project(string newText, string newQuote, bool expected)
    {
        var old = Item(MemoryKind.Decision, "Discount for them is 10 %.", "q", "Meier");

        MemoryCrossGroupHint.Holds(MemoryKind.Rule, [], newText, newQuote, old).ShouldBe(expected);
    }

    [Test]
    public void A_short_keyword_of_the_old_project_does_not_count()
    {
        var old = Item(MemoryKind.Project, "The API is new.", "q", "API");

        MemoryCrossGroupHint.Holds(MemoryKind.Preference, [], "Use the API.", "die API nehmen", old).ShouldBeFalse();
    }

    [Test]
    public void The_keywords_of_the_always_on_side_are_never_looked_at()
    {
        var old = Item(MemoryKind.Project, "Atlas is for Bern.", "q", "Atlas");

        MemoryCrossGroupHint.Holds(MemoryKind.Rule, ["Bern"], "Answer in Bern style.", "kurz in Bern", old).ShouldBeFalse();
    }

    private static MemoryItem Item(MemoryKind kind, string text, string quote, params string[] keywords) =>
        new() { Kind = kind, Text = text, OriginQuote = quote, Keywords = keywords.ToList() };
}
