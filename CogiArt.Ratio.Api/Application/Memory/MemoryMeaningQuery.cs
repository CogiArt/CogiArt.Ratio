// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Domain.Constants;

namespace CogiArt.Ratio.Api.Application.Memory;

/// <summary>
/// The question of the meaning search: the owner's SPEECH of the newest message and, when that is short, of the message before it.
/// Other segment kinds, tool results and answers never enter it (guard <c>MemorySelectionGuardTests</c>).
/// </summary>
public static class MemoryMeaningQuery
{
    private const char Separator = ' ';

    /// <param name="ownerMessages">The segments of the owner's messages of the conversation, oldest first; the last is the newest</param>
    public static string Of(IReadOnlyList<IReadOnlyList<MessageSegment>> ownerMessages)
    {
        if (ownerMessages.Count == 0)
        {
            return string.Empty;
        }

        var query = Speech(ownerMessages[^1]);
        if (query.Length < MemoryMeaningLimits.ShortQueryChars && ownerMessages.Count > 1)
        {
            query = $"{Speech(ownerMessages[^2])}{Separator}{query}".Trim();
        }

        return query.Length > MemoryMeaningLimits.QueryMaxChars ? End(query, MemoryMeaningLimits.QueryMaxChars) : query;
    }

    private static string End(string text, int maxChars)
    {
        var start = text.Length - maxChars;
        return char.IsLowSurrogate(text[start]) ? text[(start + 1)..] : text[start..];
    }

    private static string Speech(IEnumerable<MessageSegment> message) =>
        string.Join(Separator, message.Where(segment => segment.Kind == MessageSegmentKind.Speech).Select(segment => segment.Text)).Trim();
}
