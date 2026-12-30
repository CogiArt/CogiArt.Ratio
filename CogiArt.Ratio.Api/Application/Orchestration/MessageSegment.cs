// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// One part of the owner's message, in the order the owner wrote it. Heard text (conversation mode: sent without the owner having seen
/// it, possibly another voice) is <see cref="MessageSegmentKind.Pasted"/> with the mark <see cref="Heard"/>, so every reader that does
/// not name it treats it as foreign, and a version without the mark still reads the stored run. A reader that takes it as the owner's
/// request asks <see cref="IsOwnersRequest"/> (<c>HeardTextGuardTests</c> lists them all).
/// </summary>
/// <param name="Kind">Speech, pasted text, or (server-only, old request shape) unclassified</param>
/// <param name="Text">The text exactly as it came in</param>
public sealed record MessageSegment(MessageSegmentKind Kind, string Text)
{
    private readonly bool _heard;

    /// <summary>True only on a pasted segment; on any other kind the mark does not exist. Not written when false.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Heard
    {
        get => _heard && Kind == MessageSegmentKind.Pasted;
        init => _heard = value;
    }

    /// <summary>The owner's request: speech, or heard text. Never the owner's confirmed word for heard text.</summary>
    [JsonIgnore]
    public bool IsOwnersRequest => Kind == MessageSegmentKind.Speech || Heard;
}
