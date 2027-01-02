// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// The state of one run as the UI gets it: status, stop reason, the conversation from a cursor on (<see cref="MessageCount"/> is the
/// cursor of the next read), the calls waiting for the owner, the notices about missing connections, the notices about writing calls
/// (unknown outcome, not run, refused, repeat refused), which stay when the run stops, the lines about calls (where Ratio looked, what failed), the notes about drafts in Dictor, and the memory part (left out, with state None, for a recovery-restricted session). <see cref="Sequence"/> orders the runs of the owner.
/// <see cref="ForeignContent"/> is true once content that is not the owner's own words entered the conversation (pasted text, the old
/// message shape, a call of a tool or a remembered item of pasted origin in the prompt), so the UI marks an answer before it reads it aloud.
/// <see cref="Names"/> gives the owner the name behind each placeholder of the whole conversation that is known; null when the
/// conversation was given none, and left out for a recovery-restricted session.
/// </summary>
public sealed record RunView(
    Guid Id, OrchestrationRunStatus Status, OrchestrationStopReason StopReason, IReadOnlyList<RunMessageView> Messages, int MessageCount,
    IReadOnlyList<PendingConfirmationView> Pending, IReadOnlyList<ConnectionNotice> Notices, IReadOnlyList<CallNoticeView> CallNotices,
    RunMemoryView Memory, long Sequence, IReadOnlyList<CallLineView> Calls, bool ForeignContent,
    IReadOnlyList<DraftNoteView> Drafts, Guid ConversationId,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyDictionary<string, string>? Names = null,
    bool AboutMeOffered = false)
{
    /// <summary>Only on the answer to a start: help with a line was asked for, but the line is not open, so the run has no instruction.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool HelpDropped { get; init; }

    /// <summary>The notes of Auditus the run read, for the owner to open (<see cref="ReadNoteView"/>).</summary>
    public IReadOnlyList<ReadNoteView> ReadNotes { get; init; } = [];

    /// <summary>The page the run asks the screen to show (<see cref="OpenPageTool"/>); not stored, so an old conversation never opens one.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PageWishView? PageWish { get; init; }

    /// <returns>The same view with an empty memory part (state None), for a session that must not see the owner's memory</returns>
    public RunView WithoutMemory() => this with { Memory = new RunMemoryView(RunMemoryState.None, [], [], [], false, []), Names = null, AboutMeOffered = false };
}
