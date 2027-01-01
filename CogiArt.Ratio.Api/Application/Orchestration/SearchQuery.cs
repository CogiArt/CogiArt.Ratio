// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using CogiArt.Ratio.Api.Domain.Constants;

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// Whether a search call may become a card: exactly one argument <c>query</c>, a text Visus takes as it is (at most 150 characters,
/// single plain spaces only, none at an end, no control, format or otherwise invisible character) and without a name placeholder.
/// Words are never cut or repaired: the card shows exactly what is sent.
/// </summary>
public static partial class SearchQuery
{
    private const char Space = ' ';

    /// <summary>
    /// The eight kinds of placeholders Auditus gives out, as a word of their own, also as a model may rewrite them: with any dash, the
    /// minus sign, an underscore, a space or nothing between the kind and the digits, and with four digits or more.
    /// </summary>
    private const string PlaceholderPattern =
        @"(?<![\p{L}\p{N}])(?:NAME|MAIL|TEL|URL|IBAN|AHV|REF|ADDR)[\p{Pd}\u2212_ ]{0,3}[0-9]{4,}s?(?![\p{L}\p{N}])";

    /// <param name="arguments">The model's arguments</param>
    /// <returns>Null when the call may wait for the click, else what the model is told</returns>
    public static string? Refusal(JsonNode? arguments)
    {
        if (arguments is not JsonObject { Count: 1 } values
            || values[SearchProtocol.QueryArgument] is not JsonValue value || value.GetValueKind() != JsonValueKind.String
            || value.GetValue<string>() is not { } words || !IsPlain(words))
        {
            return OrchestrationTexts.SearchWordsInvalid;
        }

        return Placeholder().IsMatch(words.Normalize(NormalizationForm.FormKC)) ? OrchestrationTexts.SearchWordsHoldPlaceholder : null;
    }

    [GeneratedRegex(PlaceholderPattern, RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex Placeholder();

    private static bool IsPlain(string words) =>
        words.Length is > 0 and <= SearchProtocol.MaxQueryChars
        && words[0] != Space && words[^1] != Space
        && !words.Contains("  ", StringComparison.Ordinal)
        && words.EnumerateRunes().All(IsVisible);

    private static bool IsVisible(Rune rune) =>
        rune.Value == Space
        || Rune.GetUnicodeCategory(rune) is not (UnicodeCategory.Control or UnicodeCategory.Format or UnicodeCategory.Surrogate
            or UnicodeCategory.PrivateUse or UnicodeCategory.OtherNotAssigned or UnicodeCategory.SpaceSeparator
            or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator)
        && !IsInvisibleLetterOrMark(rune.Value) && rune != Rune.ReplacementChar;

    private static bool IsInvisibleLetterOrMark(int value) => value is
        0x034F or 0x115F or 0x1160 or 0x17B4 or 0x17B5 or 0x2800 or 0x3164 or 0xFFA0
        or (>= 0x180B and <= 0x180F) or (>= 0xFE00 and <= 0xFE0F) or (>= 0xE0100 and <= 0xE01EF);
}
