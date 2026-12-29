// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Domain.Constants;

namespace CogiArt.Ratio.Api.Application.Reading;

/// <summary>
/// The origin quote of an item made from a guess: the message, and when it is longer than a quote may be, cut at the last space
/// before the limit (never inside a surrogate pair) with an ellipsis.
/// </summary>
public static class ReadingQuote
{
    private const string Ellipsis = "…";

    public static string Of(string message)
    {
        var text = message.Trim();
        if (text.Length <= MemoryLimits.QuoteMaxChars)
        {
            return text;
        }

        var room = MemoryLimits.QuoteMaxChars - Ellipsis.Length;
        var space = text.LastIndexOf(' ', room);
        var cut = space > 0 ? space : char.IsHighSurrogate(text[room - 1]) ? room - 1 : room;
        return text[..cut].TrimEnd() + Ellipsis;
    }
}
