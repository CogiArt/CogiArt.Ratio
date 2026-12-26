// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// What of a run is stored so the conversation can be read and continued after a restart: what the owner saw, where each part of the
/// owner's words came from, and what marks the content as foreign. Never stored: confirmation cards, the model's history with its
/// tool results, the offered tools and the system prompt. The model history of a later run is rebuilt from the messages.
/// </summary>
/// <param name="ForeignContent">Missing counts as foreign</param>
public sealed record RunRecord(
    OrchestrationRunStatus Status, OrchestrationStopReason StopReason, DateTime StartedUtc, bool? ForeignContent, bool HistoryCut,
    bool AskedToWrite, IReadOnlyList<RunMessageView> Messages, IReadOnlyList<MessageSegment> OwnerSegments, CardSources? Sources,
    IReadOnlyList<CallNoticeView> CallNotices, IReadOnlyList<CallLineView> Calls, IReadOnlyList<DraftNoteView> Drafts);
