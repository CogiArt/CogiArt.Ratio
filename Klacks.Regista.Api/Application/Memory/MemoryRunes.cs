// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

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

    /// <summary>The first runes of a text, never ending inside a surrogate pair.</summary>
    /// <param name="text">Any text</param>
    /// <param name="maxRunes">The most runes kept</param>
    public static string Truncate(string text, int maxRunes)
    {
        var kept = new StringBuilder();
        var count = 0;
        foreach (var rune in text.EnumerateRunes())
        {
            if (count == maxRunes)
            {
                break;
            }

            kept.Append(rune.ToString());
            count++;
        }

        return kept.ToString();
    }
}
