// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// The names another app gives beside its answer, placeholder by placeholder, as Ratio keeps them: only for the owner's eyes, never for
/// a model, a log or another app. Only the placeholders of names are taken: the kind, four digits and an optional part; a value is one
/// visible line, capped. A placeholder that came without a usable value, or stood for two different values, is unknown for good (null).
/// </summary>
public static partial class ReadableNames
{
    public const int MaxEntries = 200;
    public const int MaxValueChars = 200;

    private const string AcceptedKind = "NAME";
    private const string NamePattern = AcceptedKind + "-[0-9]{4}(?:-[0-9])?";
    private const string PlaceholderPattern = "[A-Z]{2,8}-[0-9]{4}(?:-[0-9])?";

    /// <summary>True when the whole text is one placeholder of the pseudonymisation, of any kind.</summary>
    public static bool IsPlaceholder(string text) => WholePlaceholder().IsMatch(text);

    /// <summary>
    /// The name placeholders, cleaned; null for one without a usable value and for every name beyond <see cref="MaxEntries"/>.
    /// </summary>
    /// <param name="given">The entries as the other app gave them</param>
    public static IReadOnlyDictionary<string, string?> Clean(IReadOnlyDictionary<string, string> given)
    {
        var kept = new Dictionary<string, string?>(StringComparer.Ordinal);
        var known = 0;
        foreach (var (placeholder, value) in given.Where(entry => Placeholder().IsMatch(entry.Key)))
        {
            var line = Line(value);
            var isKnown = line.Length > 0 && known < MaxEntries;
            kept[placeholder] = isKnown ? line : null;
            known += isKnown ? 1 : 0;
        }

        return kept;
    }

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

    /// <summary>The names as the owner's view carries them: an unknown placeholder comes with an empty value, so it takes an
    /// earlier name of an older view away.</summary>
    /// <param name="names">The names, with null for unknown</param>
    public static IReadOnlyDictionary<string, string> ForOwner(IReadOnlyDictionary<string, string?> names) =>
        names.ToDictionary(entry => entry.Key, entry => entry.Value ?? string.Empty, StringComparer.Ordinal);

    /// <summary>The name placeholders a text holds, read as the page reads them: a further part counts only when no letter or digit follows.</summary>
    /// <param name="text">The text, or null</param>
    public static IEnumerable<string> In(string? text) =>
        NameInText().Matches(text ?? string.Empty).Select(match => match.Value);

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

    [GeneratedRegex("^" + NamePattern + "$", RegexOptions.CultureInvariant)]
    private static partial Regex Placeholder();

    [GeneratedRegex(@"\A" + PlaceholderPattern + @"\z", RegexOptions.CultureInvariant)]
    private static partial Regex WholePlaceholder();

    [GeneratedRegex(@"(?<![\p{L}\p{N}])" + NamePattern + @"(?=s?(?![\p{L}\p{N}]))", RegexOptions.CultureInvariant)]
    private static partial Regex NameInText();

    [GeneratedRegex(PlaceholderPattern, RegexOptions.CultureInvariant)]
    private static partial Regex PlaceholderInText();
}
