// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Domain.Constants;

namespace CogiArt.Ratio.Api.Application.Memory;

/// <summary>
/// The two questions of the meaning search: the owner's SPEECH (heard text included) of the newest message alone, and the same with the speech of the
/// previous message in front (empty when that message has no speech or there is none). Each is cut to its last characters, never
/// inside a surrogate pair. Other segment kinds, tool results and answers never enter (guard <c>MemorySelectionGuardTests</c>).
/// </summary>
public static class MemoryMeaningQuery
{
    private const char Separator = ' ';

    /// <param name="ownerMessages">The segments of the owner's messages of the conversation, oldest first; the last is the newest</param>
    public static (string Newest, string WithPrevious) Of(IReadOnlyList<IReadOnlyList<MessageSegment>> ownerMessages)
    {
        if (ownerMessages.Count == 0)
        {
            return (string.Empty, string.Empty);
        }

        var newest = Speech(ownerMessages[^1]);
        var previous = ownerMessages.Count > 1 ? Speech(ownerMessages[^2]) : string.Empty;
        var withPrevious = previous.Length == 0 ? string.Empty : $"{previous}{Separator}{newest}".Trim();
        return (Tail(newest), Tail(withPrevious));
    }

    /// <summary>The speech of one message, cut like a question.</summary>
    internal static string SpeechOf(IEnumerable<MessageSegment> message) => Tail(Speech(message));

    private static string Tail(string query)
    {
        if (query.Length <= MemoryMeaningLimits.QueryMaxChars)
        {
            return query;
        }

        var start = query.Length - MemoryMeaningLimits.QueryMaxChars;
        return query[(char.IsLowSurrogate(query[start]) ? start + 1 : start)..];
    }

    private static string Speech(IEnumerable<MessageSegment> message) =>
        string.Join(Separator, message.Where(segment => segment.IsOwnersRequest).Select(segment => segment.Text)).Trim();
}
