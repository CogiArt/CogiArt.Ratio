// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Api.Domain.Memory;

namespace CogiArt.Ratio.Api.Application.Memory;

/// <summary>
/// Whether a replacement the model names across the groups of kinds (always-on and anchored) is kept: a keyword of the anchored one of the
/// two, with at least <see cref="MemoryLimits.ContradictionKeywordMinChars"/> characters, stands in the text or the owner's sentence of the
/// other (<see cref="MemoryKeywordMatch"/>, language-blind).
/// </summary>
public static class MemoryCrossGroupHint
{
    /// <param name="kind">The kind of the new entry</param>
    /// <param name="keywords">The cleaned keywords of the new entry (read only when it is a project or decision)</param>
    /// <param name="text">The text of the new entry</param>
    /// <param name="quote">The owner's sentence of the new entry</param>
    /// <param name="old">The active item of the other group the model named</param>
    public static bool Holds(MemoryKind kind, IReadOnlyList<string> keywords, string text, string quote, MemoryItem old)
    {
        var anchoredKeywords = MemoryKinds.IsAnchored(kind) ? keywords : old.Keywords;
        string[] others = MemoryKinds.IsAnchored(kind) ? [old.Text, old.OriginQuote] : [text, quote];
        var otherTokens = others.Select(MemoryKeywordMatch.Tokens).ToList();
        return anchoredKeywords.Select(MemoryKeywordMatch.Tokens)
            .Where(tokens => tokens.Sum(MemoryRunes.Count) >= MemoryLimits.ContradictionKeywordMinChars)
            .Any(tokens => otherTokens.Any(other => MemoryKeywordMatch.Matches(tokens, other)));
    }
}
