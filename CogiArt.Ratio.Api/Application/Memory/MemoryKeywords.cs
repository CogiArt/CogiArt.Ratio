// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Domain.Constants;

namespace CogiArt.Ratio.Api.Application.Memory;

/// <summary>
/// Cleans a keyword list in one place (design 6.2), each keyword on its own: trimmed with white-space runs collapsed; dropped when it has no
/// token, when its tokens hold fewer than <see cref="MemoryLimits.KeywordMinChars"/> characters (runes) together, when it is longer than
/// <see cref="MemoryLimits.KeywordMaxChars"/>, or when its match key repeats an earlier one; at most <see cref="MemoryLimits.KeywordsMaxPerItem"/>
/// kept, in the given order. Dropping one keyword never invalidates the others.
/// </summary>
public static class MemoryKeywords
{
    /// <summary>
    /// The keywords of a text nobody gave any for: the whole text and each of its words long enough to match as the start of a longer
    /// one (no stop words, no language), cleaned like all others.
    /// </summary>
    /// <param name="text">The matter of a guess, or the owner's sentence</param>
    public static IReadOnlyList<string> OfWords(string text) =>
        Clean(new[] { text }.Concat(
            MemoryQuote.Normalize(text).Split(' ').Where(word => MemoryRunes.Count(word) >= MemoryLimits.KeywordPrefixMinChars)));

    /// <param name="keywords">Keywords from the pass or the owner; null elements are skipped (the routes refuse them before)</param>
    public static IReadOnlyList<string> Clean(IEnumerable<string?>? keywords)
    {
        var kept = new List<string>();
        var keys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var raw in keywords ?? [])
        {
            if (raw is null)
            {
                continue;
            }

            var keyword = MemoryQuote.Normalize(raw);
            var tokens = MemoryKeywordMatch.Tokens(keyword);
            if (tokens.Count == 0 || tokens.Sum(MemoryRunes.Count) < MemoryLimits.KeywordMinChars
                || MemoryRunes.Count(keyword) > MemoryLimits.KeywordMaxChars || !keys.Add(MemoryKeywordMatch.Key(keyword)))
            {
                continue;
            }

            kept.Add(keyword);
            if (kept.Count == MemoryLimits.KeywordsMaxPerItem)
            {
                break;
            }
        }

        return kept;
    }
}
