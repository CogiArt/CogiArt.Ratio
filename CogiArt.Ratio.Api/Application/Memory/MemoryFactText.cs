// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using CogiArt.Ratio.Api.Domain.Constants;

namespace CogiArt.Ratio.Api.Application.Memory;

/// <summary>
/// What the program itself keeps out of a proposed fact about the owner, whatever the model did: a phone number (seven or more digits,
/// separators between them allowed) drops the fact, and a fact of a field of "About me" loses its digits, so no postal code or house
/// number goes into it. A text with a code that stands for a value, or with the sign for a code without a meaning, is not proposed.
/// </summary>
public static partial class MemoryFactText
{
    private const string Space = " ";
    private const string SpaceBeforeEnd = " .";
    private const string End = ".";

    /// <param name="text">The proposed text</param>
    public static bool HasPhoneNumber(string text) => PhoneNumber().IsMatch(text);

    /// <param name="text">The proposed text or a keyword of it</param>
    public static bool HasPlaceholder(string text) => Placeholder().IsMatch(text);

    /// <param name="text">The proposed text of a fact of a field of "About me"</param>
    public static string WithoutDigits(string text) =>
        MemoryQuote.Normalize(DigitWords().Replace(text, Space)).Replace(SpaceBeforeEnd, End, StringComparison.Ordinal);

    [GeneratedRegex(@"(?:\d[\s\-./()]*){" + MemoryLimits.PhoneMinDigitsText + @",}")]
    private static partial Regex PhoneNumber();

    [GeneratedRegex(@"\[(?:…|\.\.\.)\]|(?<![\p{L}\p{N}])X(?:NAME|MAIL|TEL|URL|IBAN|AHV|REF|ADDR)[-_ ]?\d+", RegexOptions.IgnoreCase)]
    private static partial Regex Placeholder();

    [GeneratedRegex(@"[\p{L}]{0,3}[\-]?\d[\d\-]*")]
    private static partial Regex DigitWords();
}
