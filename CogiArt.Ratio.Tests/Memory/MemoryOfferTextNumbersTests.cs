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
    private const string WholeNumberPattern = @"\d+";

    private static readonly int[] Expected =
    [
        MemoryLimits.SendAllMaxItems,
        MemoryMeaningLimits.OfferMaxItems + MemoryMeaningLimits.KeywordExtraMaxItems,
        MemoryMeaningLimits.OfferMaxItems,
        MemoryMeaningLimits.KeywordExtraMaxItems,
        MemoryLimits.SourceQuoteMaxChars,
        MemoryLimits.SelectedMaxItems,
    ];

    [Test]
    public void Every_number_is_the_constant_it_stands_for(
        [Values("de", "en", "fr", "it")] string language,
        [Values("ratio.memory.page.send-all", "ai-settings.provider.privacy")] string key)
    {
        var path = Path.Combine(RepositoryPaths.ApiRoot(), "..", "CogiArt.Ratio.Ui", "src", "i18n", language + ".json");
        using var texts = JsonDocument.Parse(File.ReadAllText(path));

        var numbers = Regex.Matches(texts.RootElement.GetProperty(key).GetString()!, WholeNumberPattern)
            .Select(match => int.Parse(match.Value, CultureInfo.InvariantCulture));

        numbers.ShouldBe(Expected);
    }
}
