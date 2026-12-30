// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.RegularExpressions;
using CogiArt.Ratio.Api.Application.Memory;
using CogiArt.Ratio.Api.Application.Reading;
using CogiArt.Ratio.Api.Domain.Constants;

namespace CogiArt.Ratio.Api.Application.Habits;

/// <summary>
/// The question that carries a habit's sentence over into the owner's language, and its answer: one line that is not too long and holds
/// the same numbers. Whether it says the same is not checked; the owner reads it and may change it.
/// </summary>
public static partial class HabitSentenceCall
{
    private const string Shape = "Language: {0}\n\nSentence: {1}";
    private const string SentenceKey = "sentence";

    /// <param name="language">The ISO 639-1 code of the owner's language</param>
    /// <param name="sentence">The English sentence</param>
    public static string Question(string language, string sentence) =>
        string.Format(CultureInfo.InvariantCulture, Shape, language, sentence);

    /// <param name="answer">The model's answer</param>
    /// <param name="sentence">The English sentence of the question</param>
    /// <returns>Null when the answer cannot be used</returns>
    public static string? Read(string? answer, string sentence)
    {
        if (ReadingJson.Object(answer) is not { } root || root.EnumerateObject().Count() != 1
            || !root.TryGetProperty(SentenceKey, out var value) || ReadingJson.Text(value) is not { } text)
        {
            return null;
        }

        var line = MemoryQuote.Normalize(text);
        return line.Length is 0 or > HabitLimits.SentenceMaxChars || !Numbers(line).SequenceEqual(Numbers(sentence), StringComparer.Ordinal)
            ? null
            : line;
    }

    private static IEnumerable<string> Numbers(string text) =>
        Digits().Matches(text).Select(match => match.Value).Order(StringComparer.Ordinal);

    [GeneratedRegex("[0-9]+")]
    private static partial Regex Digits();
}
