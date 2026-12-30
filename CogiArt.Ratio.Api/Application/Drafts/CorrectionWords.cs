// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.Memory;
using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Domain.Constants;

namespace CogiArt.Ratio.Api.Application.Drafts;

/// <summary>
/// The owner's own words of one message: only what was typed or dictated, never pasted or heard text, and never what the model wrote to
/// Dictor. Longer words end at the last whole word that fits a rule
/// together with the kind of text in front of it.
/// </summary>
public static class CorrectionWords
{
    private const char Space = ' ';

    /// <param name="message">The segments of the owner's message</param>
    /// <returns>The words, or an empty string when the message holds none of the owner's own</returns>
    public static string Of(IReadOnlyList<MessageSegment> message)
    {
        var words = MemoryQuote.Normalize(string.Join(Space, message.Where(segment => segment.Kind == MessageSegmentKind.Speech).Select(segment => segment.Text)));
        if (words.Length <= DraftStepLimits.WordsMaxChars)
        {
            return words;
        }

        var end = words.LastIndexOf(Space, DraftStepLimits.WordsMaxChars);
        return end > 0 ? words[..end] : string.Empty;
    }
}
