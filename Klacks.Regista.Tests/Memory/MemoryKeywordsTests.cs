// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Regista.Api.Application.Memory;
using Shouldly;

namespace Klacks.Regista.Tests.Memory;

/// <summary>Cleaning of a keyword list (design 6.2): each keyword on its own; trimmed and collapsed, at least one token, 2 to 40 characters, distinct by match key, at most eight, order kept.</summary>
[TestFixture]
public class MemoryKeywordsTests
{
    [Test]
    public void Cleans_each_keyword_on_its_own()
    {
        var cleaned = MemoryKeywords.Clean(["  Atlas ", "atlas", "EU", "X", null, "", "!!!", "Spitex   Zürich", new string('x', 41), "Abgabe"]);

        cleaned.ShouldBe(["Atlas", "EU", "Spitex Zürich", "Abgabe"]);
    }

    [Test]
    public void Keeps_at_most_eight_and_drops_the_rest()
    {
        MemoryKeywords.Clean(Enumerable.Range(1, 12).Select(number => $"word{number}")).ShouldBe(
            Enumerable.Range(1, 8).Select(number => $"word{number}").ToList());
    }

    [Test]
    public void A_missing_list_is_empty()
    {
        MemoryKeywords.Clean(null).ShouldBeEmpty();
    }
}
