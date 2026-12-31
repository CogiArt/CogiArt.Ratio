// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text;
using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Api.Domain.Memory;

namespace CogiArt.Ratio.Api.Application.Memory;

/// <summary>
/// The block of the confirmed facts about the owner in the system prompt, in every run without a keyword search: the newest
/// <see cref="MemoryLimits.OwnerFactsMaxItems"/> facts at most, one line each with the day it was said, while the lines fit
/// <see cref="MemoryLimits.OwnerFactsBlockMaxChars"/> characters.
/// </summary>
public static class MemoryFactsBlock
{
    private const char LineBreak = '\n';

    /// <param name="facts">The facts to send, oldest first</param>
    /// <param name="zone">The zone the days are read in, the one of the prompt's own day</param>
    /// <returns>The block (empty without a fact) and the facts in it</returns>
    public static (string Text, IReadOnlyList<MemoryItem> Included) Build(IReadOnlyList<MemoryItem> facts, TimeZoneInfo zone)
    {
        var lines = new StringBuilder();
        var included = new List<MemoryItem>();
        foreach (var fact in facts.Reverse().Take(MemoryLimits.OwnerFactsMaxItems))
        {
            var line = Line(MemoryPromptBlock.Entry(fact), fact.CreatedUtc, zone);
            if (lines.Length + line.Length <= MemoryLimits.OwnerFactsBlockMaxChars)
            {
                lines.Append(line);
                included.Add(fact);
            }
        }

        return included.Count == 0 ? (string.Empty, included) : (MemoryTexts.FactsBlockHeading + LineBreak + lines, included);
    }

    /// <summary>Whether all these facts go into the block, counted with the lines it writes (a day always takes the same length).</summary>
    /// <param name="entries">The facts' entries (<see cref="MemoryPromptBlock.Entry(MemoryItem)"/>)</param>
    public static bool Fits(IReadOnlyCollection<string> entries) =>
        entries.Count <= MemoryLimits.OwnerFactsMaxItems
        && entries.Sum(entry => Line(entry, DateTime.UnixEpoch, TimeZoneInfo.Utc).Length) <= MemoryLimits.OwnerFactsBlockMaxChars;

    private static string Line(string entry, DateTime saidUtc, TimeZoneInfo zone) => string.Format(
        CultureInfo.InvariantCulture, MemoryTexts.FactsBlockLine, MemoryQuote.Normalize(entry),
        TimeZoneInfo.ConvertTimeFromUtc(saidUtc, zone).ToString(MemoryTexts.SourceDateFormat, CultureInfo.InvariantCulture)) + LineBreak;
}
