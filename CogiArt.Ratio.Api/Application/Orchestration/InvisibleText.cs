// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text;

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// Makes every character of a text the owner is asked to confirm visible: format characters (direction overrides, zero width, tag
/// characters), control characters except line breaks and tabs, line and paragraph separators, private and unassigned characters,
/// half surrogate pairs, blank fillers and variation selectors (except the emoji one) are written as their <c>\u</c> escapes. A CR LF
/// pair becomes one line break.
/// </summary>
public static class InvisibleText
{
    private const string UnicodeEscapeFormat = "\\u{0:x4}";
    private const int EmojiVariationSelector = 0xFE0F;

    /// <param name="text">The text to show</param>
    public static string Reveal(string text)
    {
        var shown = new StringBuilder(text.Length);
        for (var index = 0; index < text.Length; index++)
        {
            var paired = char.IsSurrogatePair(text, index);
            if (text[index] == '\r' && index + 1 < text.Length && text[index + 1] == '\n')
            {
                continue;
            }

            var length = paired ? 2 : 1;
            if (Hidden(paired ? char.ConvertToUtf32(text, index) : text[index]))
            {
                for (var unit = 0; unit < length; unit++)
                {
                    shown.AppendFormat(CultureInfo.InvariantCulture, UnicodeEscapeFormat, (int)text[index + unit]);
                }
            }
            else
            {
                shown.Append(text, index, length);
            }

            index += length - 1;
        }

        return shown.ToString();
    }

    private static bool Hidden(int code)
    {
        if (code is '\n' or '\t' or EmojiVariationSelector)
        {
            return false;
        }

        if (code is 0x034F or 0x115F or 0x1160 or 0x17B4 or 0x17B5 or 0x2800 or 0x3164 or 0xFFA0
            or (>= 0x180B and <= 0x180F) or (>= 0xFE00 and <= 0xFE0E) or (>= 0xE0000 and <= 0xE0FFF) or (>= 0xD800 and <= 0xDFFF))
        {
            return true;
        }

        var category = CharUnicodeInfo.GetUnicodeCategory(code);
        return category is UnicodeCategory.Format or UnicodeCategory.Control or UnicodeCategory.LineSeparator
            or UnicodeCategory.ParagraphSeparator or UnicodeCategory.PrivateUse or UnicodeCategory.OtherNotAssigned;
    }
}
