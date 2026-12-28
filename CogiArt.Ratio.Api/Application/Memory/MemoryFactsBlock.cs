// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text;
using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Api.Domain.Memory;

namespace CogiArt.Ratio.Api.Application.Memory;

/// <summary>
/// The block of the confirmed facts about the owner in the system prompt, in every run without a keyword search: the newest
/// <see cref="MemoryLimits.OwnerFactsMaxItems"/> facts at most, one line each, while the lines fit
/// <see cref="MemoryLimits.OwnerFactsBlockMaxChars"/> characters.
/// </summary>
public static class MemoryFactsBlock
{
    private const char LineBreak = '\n';

    /// <param name="facts">The facts to send, oldest first</param>
    /// <returns>The block (empty without a fact) and the facts in it</returns>
    public static (string Text, IReadOnlyList<MemoryItem> Included) Build(IReadOnlyList<MemoryItem> facts)
    {
        var lines = new StringBuilder();
        var included = new List<MemoryItem>();
        foreach (var fact in facts.Reverse().Take(MemoryLimits.OwnerFactsMaxItems))
        {
            var line = string.Format(CultureInfo.InvariantCulture, MemoryTexts.PromptBlockLine, MemoryQuote.Normalize(MemoryPromptBlock.Entry(fact))) + LineBreak;
            if (lines.Length + line.Length <= MemoryLimits.OwnerFactsBlockMaxChars)
            {
                lines.Append(line);
                included.Add(fact);
            }
        }

        return included.Count == 0 ? (string.Empty, included) : (MemoryTexts.FactsBlockHeading + LineBreak + lines, included);
    }
}
