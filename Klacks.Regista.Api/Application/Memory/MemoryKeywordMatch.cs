// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text;
using Klacks.Regista.Api.Domain.Constants;

namespace Klacks.Regista.Api.Application.Memory;

/// <summary>
/// The language-blind keyword match of the selection (design 6.3): a text is normalised (Unicode NFKC, invariant lower case) and cut into
/// tokens of word characters (letters, digits and the combining marks Mn, Mc, Me); a keyword matches when its tokens occur one after the
/// other, each equal, except that the last keyword token may also start a longer token when it has at least
/// <see cref="MemoryLimits.KeywordPrefixMinChars"/> characters. No stemming, no stop words, no accent folding: that would be knowledge of a language.
/// </summary>
public static class MemoryKeywordMatch
{
    private const char Separator = ' ';

    /// <param name="text">Any text</param>
    public static IReadOnlyList<string> Tokens(string text)
    {
        var tokens = new List<string>();
        var current = new StringBuilder();
        foreach (var rune in text.Normalize(NormalizationForm.FormKC).ToLowerInvariant().EnumerateRunes())
        {
            if (IsWordRune(rune))
            {
                current.Append(rune.ToString());
                continue;
            }

            if (current.Length > 0)
            {
                tokens.Add(current.ToString());
                current.Clear();
            }
        }

        if (current.Length > 0)
        {
            tokens.Add(current.ToString());
        }

        return tokens;
    }

    /// <summary>The match key of a keyword: its tokens joined by one space (for duplicates, the weight and the length rule).</summary>
    /// <param name="keyword">A keyword</param>
    public static string Key(string keyword) => string.Join(Separator, Tokens(keyword));

    /// <param name="keywordTokens">The tokens of one keyword</param>
    /// <param name="textTokens">The tokens of the text matched against</param>
    public static bool Matches(IReadOnlyList<string> keywordTokens, IReadOnlyList<string> textTokens)
    {
        if (keywordTokens.Count == 0)
        {
            return false;
        }

        for (var start = 0; start + keywordTokens.Count <= textTokens.Count; start++)
        {
            var matched = true;
            for (var index = 0; index < keywordTokens.Count && matched; index++)
            {
                var keyword = keywordTokens[index];
                var token = textTokens[start + index];
                matched = string.Equals(keyword, token, StringComparison.Ordinal)
                    || (index == keywordTokens.Count - 1 && MemoryRunes.Count(keyword) >= MemoryLimits.KeywordPrefixMinChars
                        && token.StartsWith(keyword, StringComparison.Ordinal));
            }

            if (matched)
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsWordRune(Rune rune) =>
        Rune.IsLetterOrDigit(rune) || Rune.GetUnicodeCategory(rune) is UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark or UnicodeCategory.EnclosingMark;
}
