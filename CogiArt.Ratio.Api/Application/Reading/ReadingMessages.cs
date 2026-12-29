// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.Memory;
using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Domain.Constants;

namespace CogiArt.Ratio.Api.Application.Reading;

/// <summary>
/// The input filter of the weekly reading, newest first: only the owner's message of a run that was answered, sent after
/// <c>after</c>, every segment speech, at most <see cref="ReadingLimits.MessageMaxChars"/> characters. Anything else stays out whole.
/// Answered means an answered run with a text of Ratio: a stopped run may hold a text from before a tool call, and is left out.
/// </summary>
public static class ReadingMessages
{
    private const string SegmentSeparator = "\n\n";

    /// <param name="conversations">The owner's readable conversations</param>
    /// <param name="after">Only messages sent after this moment</param>
    public static IReadOnlyList<ReadingMessage> Usable(IReadOnlyList<IReadOnlyList<OrchestrationRunState>> conversations, DateTime after) =>
        conversations
            .SelectMany(runs => runs)
            .Where(run => run.StartedUtc > after && run.Status == OrchestrationRunStatus.Answered && run.Answers().Count > 0)
            .OrderByDescending(run => run.StartedUtc).ThenByDescending(run => run.Sequence)
            .Select(run => (Run: run, Text: TextOf(run.OwnerSegments)))
            .Where(entry => entry.Text.Length > 0)
            .Select(entry => new ReadingMessage(entry.Run.Id, entry.Run.ConversationId, entry.Run.StartedUtc, entry.Text))
            .ToList();

    /// <summary>The message on one line, or empty when it is not usable. One line, so no message can pass for two.</summary>
    /// <param name="segments">The owner's segments of the run</param>
    public static string TextOf(IReadOnlyList<MessageSegment> segments)
    {
        if (segments.Count == 0 || segments.Any(segment => segment.Kind != MessageSegmentKind.Speech))
        {
            return string.Empty;
        }

        var whole = string.Join(SegmentSeparator, segments.Select(segment => segment.Text));
        return whole.Length > ReadingLimits.MessageMaxChars ? string.Empty : MemoryQuote.Normalize(whole);
    }
}
