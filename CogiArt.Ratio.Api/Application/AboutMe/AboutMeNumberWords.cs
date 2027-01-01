// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;

namespace CogiArt.Ratio.Api.Application.AboutMe;

/// <summary>
/// German number words as they are said in an address, with the usual slips of the speech recognition that leave one value. House number and postal code stand side by side without a comma: they are told
/// apart only when no other division of the words gives a valid pair, else nothing is read.
/// </summary>
internal static class AboutMeNumberWords
{
    private const string Thousand = "tausend";
    private const string Hundred = "hundert";
    private const string And = "und";

    // Alone it is the article, in «einundzwanzig» the number.
    private const string One = "ein";
    private const int ThousandValue = 1000;
    private const int HundredValue = 100;
    private const int TenValue = 10;
    private const int FirstTen = 2;
    private const int MaxHouseNumber = 999;
    private const int ShortPostalCode = 4;
    private const int LongPostalCode = 5;

    private static readonly string[] Small =
    [
        "null", "eins", "zwei", "drei", "vier", "fünf", "sechs", "sieben", "acht", "neun", "zehn", "elf", "zwölf", "dreizehn", "vierzehn",
        "fünfzehn", "sechzehn", "siebzehn", "achtzehn", "neunzehn",
    ];

    private static readonly Dictionary<string, int> SmallSlips = new(StringComparer.Ordinal)
    {
        ["siebenzehn"] = 17, ["sechszehn"] = 16, ["fuffzehn"] = 15,
    };

    private static readonly Dictionary<string, int> HeadSlips = new(StringComparer.Ordinal) { ["sieb"] = 7, ["sech"] = 6 };

    private static readonly (string Said, string Meant)[] TenSlips =
        [("siebenzig", "siebzig"), ("sechszig", "sechzig"), ("dreizig", "dreissig"), ("fuffzig", "fünfzig")];

    private static readonly string[] Tens = ["zwanzig", "dreissig", "vierzig", "fünfzig", "sechzig", "siebzig", "achtzig", "neunzig"];

    /// <summary>The value of one word, or null when it is no number.</summary>
    public static int? Value(string word)
    {
        if (string.Equals(word, One, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var text = word.ToLowerInvariant().Replace("ß", "ss", StringComparison.Ordinal);
        return Scaled(text, Thousand, ThousandValue, rest => Scaled(rest, Hundred, HundredValue, BelowHundred));
    }

    /// <summary>The house number, and the postal code when one follows it; null when the words can be divided in no or in more than one way.</summary>
    /// <param name="words">The number words behind the street, at least one</param>
    public static (int House, string? PostalCode)? Divide(IReadOnlyList<string> words)
    {
        if (PostalCode(words) is not null || Enumerable.Range(2, words.Count - 1).Any(count => House(words, count) && Ends(words, count)))
        {
            return null;
        }

        return House(words, 1) && Ends(words, 1) ? (Value(words[0])!.Value, PostalCode([.. words.Skip(1)])) : null;
    }

    private static bool House(IReadOnlyList<string> words, int count)
    {
        string[] first = [.. words.Take(count)];
        return Value(string.Concat(first)) is > 0 and <= MaxHouseNumber
            || (Digits(first) is { } digits && digits[0] != '0' && digits.Length < ShortPostalCode);
    }

    private static bool Ends(IReadOnlyList<string> words, int count) => count == words.Count || PostalCode([.. words.Skip(count)]) is not null;

    /// <summary>The postal code of four or five digits the words say, or null.</summary>
    public static string? PostalCode(IReadOnlyList<string> words)
    {
        var code = Value(string.Concat(words)) is { } value and >= ThousandValue ? value.ToString(CultureInfo.InvariantCulture) : Digits(words);
        return code?.Length is ShortPostalCode or LongPostalCode ? code : null;
    }

    // «zwei vier null fünf», «vierundzwanzig null fünf»: one after the other, none above ninety-nine.
    private static string? Digits(IReadOnlyList<string> words)
    {
        var values = words.Select(Value).ToList();
        return values.Count > 0 && values.All(value => value < HundredValue)
            ? string.Concat(values.Select(value => value!.Value.ToString(CultureInfo.InvariantCulture)))
            : null;
    }

    private static int? Scaled(string text, string unit, int factor, Func<string, int?> below)
    {
        var at = text.IndexOf(unit, StringComparison.Ordinal);
        if (at < 0)
        {
            return below(text);
        }

        var rest = text[(at + unit.Length)..];
        rest = rest.StartsWith(And, StringComparison.Ordinal) ? rest[And.Length..] : rest;
        var count = at == 0 ? 1 : Head(text[..at]) ?? BelowHundred(text[..at]);
        var added = rest.Length == 0 ? 0 : below(rest);
        return count > 0 && (added > 0 || rest.Length == 0) && added < factor ? (count * factor) + added : null;
    }

    private static int? BelowHundred(string text)
    {
        if (Unit(text) is { } small)
        {
            return small;
        }

        if (Array.Find(TenSlips, slip => text.EndsWith(slip.Said, StringComparison.Ordinal)) is { Said: { } said, Meant: var meant })
        {
            text = text[..^said.Length] + meant;
        }

        var ten = Array.FindIndex(Tens, name => text.EndsWith(name, StringComparison.Ordinal));
        if (ten < 0)
        {
            return null;
        }

        var value = (ten + FirstTen) * TenValue;
        var head = text[..^Tens[ten].Length];
        if (head.Length == 0)
        {
            return value;
        }

        return head.EndsWith(And, StringComparison.Ordinal) && (Head(head[..^And.Length]) ?? Unit(head[..^And.Length])) is > 0 and < TenValue and { } unit ? value + unit : null;
    }

    // «sieb» and «sech» count only in front of the rest of a number: alone they are no number.
    private static int? Head(string text) => HeadSlips.TryGetValue(text, out var value) ? value : null;

    private static int? Unit(string text) => text switch
    {
        One => 1,
        "zwo" => 2,
        _ when SmallSlips.TryGetValue(text, out var slip) => slip,
        _ => Array.IndexOf(Small, text) is >= 0 and var index ? index : null,
    };
}
