// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Presentation.Constants;

namespace CogiArt.Ratio.Api.Presentation.Endpoints;

/// <summary>
/// Turns the request body into the owner's segments. Segments under the fail-closed rule: only a segment whose kind is exactly "Speech"
/// is speech; exactly "Heard" is pasted with the heard mark; a missing or any other kind (also "Unclassified") is pasted. The old shape (only <c>message</c>) becomes one server-only
/// unclassified segment, trimmed as before, so the model gets exactly the text it got before segments existed. Both fields together are
/// ambiguous: null (body invalid); so is a null element in the segments.
/// </summary>
public static class RunInputSegments
{
    /// <param name="input">The request body</param>
    public static IReadOnlyList<MessageSegment>? Of(RunInput input)
    {
        if (input.Message is { } message)
        {
            return input.Segments is null ? [new MessageSegment(MessageSegmentKind.Unclassified, message.Trim())] : null;
        }

        var elements = input.Segments ?? [];
        return elements.Any(segment => segment is null)
            ? null
            : elements.Select(SegmentOf).ToList();
    }

    private static MessageSegment SegmentOf(RunSegmentInput segment)
    {
        var text = segment.Text ?? string.Empty;
        return string.Equals(segment.Kind, RunSegmentKinds.Heard, StringComparison.Ordinal)
            ? new MessageSegment(MessageSegmentKind.Pasted, text) { Heard = true }
            : new MessageSegment(KindOf(segment.Kind), text);
    }

    private static MessageSegmentKind KindOf(string? kind) =>
        string.Equals(kind, nameof(MessageSegmentKind.Speech), StringComparison.Ordinal) ? MessageSegmentKind.Speech : MessageSegmentKind.Pasted;
}
