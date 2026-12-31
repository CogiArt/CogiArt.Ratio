// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// What of a run is stored so the conversation can be read and continued after a restart: what the owner saw, where each part of the
/// owner's words came from, and what marks the content as foreign. Never stored: confirmation cards, the model's history with its
/// tool results, the offered tools and the system prompt. The model history of a later run is rebuilt from the messages.
/// </summary>
/// <param name="ForeignContent">Missing counts as foreign</param>
/// <param name="Names">The names behind placeholders this run was given (<see cref="ReadableNames"/>), for the owner alone; null when
/// it was given none</param>
/// <param name="ReadNotes">The notes of Auditus the run read, for the owner to open; null when it read none. A release that does not
/// know the field skips it</param>
public sealed record RunRecord(
    OrchestrationRunStatus Status, OrchestrationStopReason StopReason, DateTime StartedUtc, bool? ForeignContent, bool HistoryCut,
    bool AskedToWrite, IReadOnlyList<RunMessageView> Messages, IReadOnlyList<MessageSegment> OwnerSegments, CardSources? Sources,
    IReadOnlyList<CallNoticeView> CallNotices, IReadOnlyList<CallLineView> Calls, IReadOnlyList<DraftNoteView> Drafts,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyDictionary<string, string?>? Names = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<ReadNoteView>? ReadNotes = null);
