// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text;
using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Api.Domain.Memory;

namespace CogiArt.Ratio.Api.Application.Memory;

/// <summary>
/// The second memory block of the system prompt (design 8): the fixed heading, then one line per selected item with its kind, text,
/// source date and quote (an item of pasted origin says so). White space in text and quote becomes one space, so an item never leaves
/// its line; the quote is cut to <see cref="MemoryLimits.SourceQuoteMaxChars"/> runes (never inside a text element) with an ellipsis. Lines are added in rank
/// order while they fit the rune cap; a line that does not fit is skipped and a later, shorter one may still fit.
/// </summary>
public static class MemorySelectedBlock
{
    private const char LineBreak = '\n';

    /// <param name="matches">The ranked matches from the selection</param>
    /// <param name="maxLineChars">The most runes all lines together may take, the heading not counted</param>
    /// <param name="zone">The zone the source date is read in, the one of the prompt's own day; null reads it in UTC</param>
    public static MemorySelectedBlockResult Build(IReadOnlyList<MemorySelectionMatch> matches, int maxLineChars, TimeZoneInfo? zone = null)
    {
        var lines = new StringBuilder();
        var included = new List<MemorySelectionMatch>();
        var capped = false;
        var runes = 0;
        foreach (var match in matches)
        {
            var line = Line(match.Item, zone ?? TimeZoneInfo.Utc);
            var lineRunes = MemoryRunes.Count(line);
            if (runes + lineRunes > maxLineChars)
            {
                capped = true;
                continue;
            }

            lines.Append(line);
            runes += lineRunes;
            included.Add(match);
        }

        if (included.Count == 0)
        {
            return new MemorySelectedBlockResult(string.Empty, [], capped);
        }

        var text = new StringBuilder().Append(MemoryTexts.SelectedBlockHeading).Append(LineBreak).Append(lines).ToString();
        return new MemorySelectedBlockResult(text, included, capped);
    }

    private static string Line(MemoryItem item, TimeZoneInfo zone)
    {
        var quote = MemoryQuote.Normalize(item.OriginQuote);
        if (MemoryRunes.Count(quote) > MemoryLimits.SourceQuoteMaxChars)
        {
            quote = MemoryRunes.Truncate(quote, MemoryLimits.SourceQuoteMaxChars) + MemoryTexts.QuoteEllipsis;
        }

        var format = MemoryOrigins.IsPasted(item.Origin) ? MemoryTexts.SelectedBlockPastedLine : MemoryTexts.SelectedBlockLine;
        var date = TimeZoneInfo.ConvertTimeFromUtc(item.CreatedUtc, zone).ToString(MemoryTexts.SourceDateFormat, CultureInfo.InvariantCulture);
        return string.Format(CultureInfo.InvariantCulture, format, item.Kind, MemoryQuote.Normalize(item.Text), date, quote) + LineBreak;
    }
}
