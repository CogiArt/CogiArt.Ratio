// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.Memory;
using CogiArt.Ratio.Api.Domain.Constants;

namespace CogiArt.Ratio.Api.Application.Reading;

/// <summary>
/// The keywords of an item made from a guess: the whole matter and each of its words long enough to match as the start of a longer
/// one (no stop words, no language), cleaned by <see cref="MemoryKeywords"/>.
/// </summary>
public static class GuessKeywords
{
    public static IReadOnlyList<string> Of(string matter) =>
        MemoryKeywords.Clean(new[] { matter }.Concat(
            MemoryQuote.Normalize(matter).Split(' ').Where(word => MemoryRunes.Count(word) >= MemoryLimits.KeywordPrefixMinChars)));
}
