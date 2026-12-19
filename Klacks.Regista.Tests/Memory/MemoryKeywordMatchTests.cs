// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Regista.Api.Application.Memory;
using Shouldly;

namespace Klacks.Regista.Tests.Memory;

/// <summary>
/// The keyword match of stage 2 (design 6.3): NFKC and invariant lower case, tokens of letters, digits and combining marks, whole tokens,
/// the last keyword token may start a longer word from four characters on. Language-blind: the test sentences are data, the code knows no language.
/// </summary>
[TestFixture]
public class MemoryKeywordMatchTests
{
    [TestCase("Atlas", "Wie steht es um Atlas?", true)]
    [TestCase("atlas", "Das ATLAS-Projekt", true)]
    [TestCase("hosting", "Welcher Hostinganbieter war es?", true)]
    [TestCase("hosting", "Wir nutzen Webhosting", false)]
    [TestCase("api", "Die APIs sind langsam", false)]
    [TestCase("api", "Die API ist langsam", true)]
    [TestCase("EU", "Gilt das in der EU?", true)]
    [TestCase("EU", "Gilt das in Europa?", false)]
    [TestCase("Spitex Zürich", "für die spitex zürich", true)]
    [TestCase("Spitex Zürich", "Spitex in Zürich", false)]
    [TestCase("Müller", "Herr Mueller", false)]
    [TestCase("Mail", "Der Mailserver ist down", true)]
    [TestCase("Spitex Zürich", "Spitexdienst Zürich", false)]
    [TestCase("ｆｕｌｌｗｉｄｔｈ", "fullwidth text", true)]
    [TestCase("हिन्दी", "यह हिन्दी पाठ है", true)]
    public void Matches_whole_tokens_and_a_prefix_of_the_last_token(string keyword, string text, bool expected)
    {
        MemoryKeywordMatch.Matches(MemoryKeywordMatch.Tokens(keyword), MemoryKeywordMatch.Tokens(text)).ShouldBe(expected);
    }

    [Test]
    public void A_combining_mark_does_not_split_a_word()
    {
        MemoryKeywordMatch.Tokens("हिन्दी").Count.ShouldBe(1);
    }

    [Test]
    public void An_empty_keyword_never_matches()
    {
        MemoryKeywordMatch.Matches([], MemoryKeywordMatch.Tokens("anything")).ShouldBeFalse();
    }

    [Test]
    public void The_key_joins_the_normalised_tokens()
    {
        MemoryKeywordMatch.Key("  Spitex   ZÜRICH! ").ShouldBe("spitex zürich");
    }

    [TestCase(3, false)]
    [TestCase(4, true)]
    public void The_prefix_minimum_counts_runes(int keywordRunes, bool expected)
    {
        var letter = char.ConvertFromUtf32(0x20000);
        var keyword = string.Concat(Enumerable.Repeat(letter, keywordRunes));

        MemoryKeywordMatch.Matches(MemoryKeywordMatch.Tokens(keyword), MemoryKeywordMatch.Tokens(keyword + "x")).ShouldBe(expected);
    }
}
