// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.Orchestration;

namespace CogiArt.Ratio.Api.Application.Actions;

/// <summary>One run that made at least one call: ids, a time and enums only, so it can hold no content.</summary>
public sealed record ActionRun
{
    public Guid RunId { get; set; }

    public int OwnerId { get; set; }

    public Guid ConversationId { get; set; }

    public DateTime StartedUtc { get; set; }

    public ActionStartedBy StartedBy { get; set; }

    public OrchestrationRunStatus Status { get; set; }

    public OrchestrationStopReason StopReason { get; set; }
}
