// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text;
using Klacks.Regista.Api.Domain.Constants;

namespace Klacks.Regista.Api.Application.Memory;

/// <summary>
/// The block of the owner's active items in the system prompt: the fixed heading, then one line per item (every white-space run, line breaks and U+2028/U+2029 included, becomes one space, so an item can never leave its line); empty without items. The
/// whole block may hold at most <see cref="MemoryLimits.BlockMaxChars"/> characters; a new or changed item that would pass it is
/// refused (nothing is dropped silently).
/// </summary>
public static class MemoryPromptBlock
{
    private const char LineBreak = '\n';

    /// <param name="texts">The active items' texts, oldest first</param>
    public static string Build(IEnumerable<string> texts)
    {
        var lines = texts.ToList();
        if (lines.Count == 0)
        {
            return string.Empty;
        }

        var block = new StringBuilder().Append(MemoryTexts.PromptBlockHeading).Append(LineBreak);
        foreach (var text in lines)
        {
            block.Append(string.Format(CultureInfo.InvariantCulture, MemoryTexts.PromptBlockLine, MemoryQuote.Normalize(text))).Append(LineBreak);
        }

        return block.ToString();
    }

    /// <param name="texts">The texts the block would hold</param>
    public static bool Fits(IEnumerable<string> texts) => Build(texts).Length <= MemoryLimits.BlockMaxChars;
}
