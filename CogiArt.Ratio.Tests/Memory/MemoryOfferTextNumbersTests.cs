// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Tests.Architecture;
using Shouldly;

namespace CogiArt.Ratio.Tests.Memory;

/// <summary>
/// The texts that tell the owner what goes to the AI provider state the limits of the program: every whole number in them, in the
/// order of the sentences, is the constant it stands for, in all four languages.
/// </summary>
[TestFixture]
public class MemoryOfferTextNumbersTests
{
    private const string PrivacyKey = "ai-settings.provider.privacy";
    private const string WholeNumberPattern = @"\d+";

    private static readonly int[] Expected =
    [
        MemoryLimits.SendAllMaxItems,
        MemoryMeaningLimits.OfferMaxItems + MemoryMeaningLimits.KeywordExtraMaxItems,
        MemoryMeaningLimits.OfferMaxItems,
        MemoryMeaningLimits.KeywordExtraMaxItems,
        MemoryLimits.SourceQuoteMaxChars,
        MemoryLimits.SelectedMaxItems,
        MemoryLimits.SendAllMaxItems,
        MemoryMeaningLimits.SentenceMessages,
    ];

    [Test]
    public void Every_number_is_the_constant_it_stands_for(
        [Values("de", "en", "fr", "it")] string language,
        [Values("ratio.memory.page.send-all", PrivacyKey)] string key)
    {
        var expected = key == PrivacyKey ? [.. Expected, ReadingLimits.DeclinedMinDays] : Expected;

        Numbers(language, key).ShouldBe(expected);
    }

    [Test]
    public void The_note_without_a_search_by_meaning_names_the_same_limit([Values("de", "en", "fr", "it")] string language)
    {
        Numbers(language, "ratio.memory.page.keywords-only").ShouldBe([MemoryLimits.SendAllMaxItems]);
    }

    private static List<int> Numbers(string language, string key)
    {
        var path = Path.Combine(RepositoryPaths.ApiRoot(), "..", "CogiArt.Ratio.Ui", "src", "i18n", language + ".json");
        using var texts = JsonDocument.Parse(File.ReadAllText(path));
        return Regex.Matches(texts.RootElement.GetProperty(key).GetString()!, WholeNumberPattern)
            .Select(match => int.Parse(match.Value, CultureInfo.InvariantCulture))
            .ToList();
    }
}
