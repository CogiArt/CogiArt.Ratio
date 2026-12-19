// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text;

namespace Klacks.Regista.Api.Application.Memory;

/// <summary>
/// Counts the characters of a text as Unicode scalar values (runes), so a character outside the Basic Multilingual Plane counts once
/// and not as two UTF-16 units.
/// </summary>
public static class MemoryRunes
{
    /// <param name="text">Any text</param>
    public static int Count(string text) => text.EnumerateRunes().Count();

    /// <summary>
    /// The longest start of a text that is made of whole text elements (a base character stays with its combining marks, an emoji
    /// sequence or a flag is never split) and holds at most the given number of runes.
    /// </summary>
    /// <param name="text">Any text</param>
    /// <param name="maxRunes">The most runes kept</param>
    public static string Truncate(string text, int maxRunes)
    {
        var kept = new StringBuilder();
        var count = 0;
        var elements = StringInfo.GetTextElementEnumerator(text);
        while (elements.MoveNext())
        {
            var element = (string)elements.Current;
            count += Count(element);
            if (count > maxRunes)
            {
                break;
            }

            kept.Append(element);
        }

        return kept.ToString();
    }
}
