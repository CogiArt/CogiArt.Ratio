// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// The names another app gives beside its answer, placeholder by placeholder, as Ratio keeps them: only for the owner's eyes, never for
/// a model, a log or another app. A placeholder is a kind of up to eight capitals, four digits and an optional part, whatever the kind;
/// a value is one visible line, capped. A placeholder that stood for two different values is unknown for good (null).
/// </summary>
public static partial class ReadableNames
{
    public const int MaxEntries = 200;
    public const int MaxValueChars = 200;

    private const string PlaceholderPattern = "[A-Z]{2,8}-[0-9]{4}(?:-[0-9])?";

    /// <summary>The entries worth keeping, cleaned.</summary>
    /// <param name="given">The entries as the other app gave them</param>
    public static IReadOnlyDictionary<string, string> Clean(IReadOnlyDictionary<string, string> given) =>
        given.Where(entry => Placeholder().IsMatch(entry.Key))
            .Select(entry => (entry.Key, Value: Line(entry.Value)))
            .Where(entry => entry.Value.Length > 0)
            .Take(MaxEntries)
            .ToDictionary(entry => entry.Key, entry => entry.Value, StringComparer.Ordinal);

    /// <param name="names">The names so far; null stands for unknown</param>
    /// <param name="more">Further entries; a different value makes the placeholder unknown</param>
    public static void Add(Dictionary<string, string?> names, IEnumerable<KeyValuePair<string, string?>> more)
    {
        foreach (var (placeholder, value) in more)
        {
            names[placeholder] = !names.TryGetValue(placeholder, out var held) || string.Equals(held, value, StringComparison.Ordinal)
                ? value
                : null;
        }
    }

    /// <summary>The placeholders whose value is known.</summary>
    /// <param name="names">The names, with null for unknown</param>
    public static IReadOnlyDictionary<string, string> Known(IReadOnlyDictionary<string, string?> names) =>
        names.Where(entry => entry.Value is not null).ToDictionary(entry => entry.Key, entry => entry.Value!, StringComparer.Ordinal);

    /// <summary>Where a text may be cut at <paramref name="length"/>: before a placeholder the cut would go through.</summary>
    /// <param name="text">The text</param>
    /// <param name="length">The wished length</param>
    public static int CutBefore(string text, int length)
    {
        foreach (Match match in PlaceholderInText().Matches(text))
        {
            if (match.Index < length && match.Index + match.Length > length)
            {
                return match.Index;
            }
        }

        return length;
    }

    private static string Line(string value)
    {
        var line = new StringBuilder(value.Length);
        var space = false;
        foreach (var rune in value.EnumerateRunes())
        {
            if (Rune.IsWhiteSpace(rune))
            {
                space = line.Length > 0;
                continue;
            }

            if (Rune.GetUnicodeCategory(rune) is UnicodeCategory.Control or UnicodeCategory.Format or UnicodeCategory.PrivateUse
                or UnicodeCategory.OtherNotAssigned)
            {
                continue;
            }

            if (line.Length + rune.Utf16SequenceLength + (space ? 1 : 0) > MaxValueChars)
            {
                break;
            }

            if (space)
            {
                line.Append(' ');
                space = false;
            }

            line.Append(rune.ToString());
        }

        return line.ToString();
    }

    [GeneratedRegex("^" + PlaceholderPattern + "$", RegexOptions.CultureInvariant)]
    private static partial Regex Placeholder();

    [GeneratedRegex(PlaceholderPattern, RegexOptions.CultureInvariant)]
    private static partial Regex PlaceholderInText();
}
