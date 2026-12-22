// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// The answer to a run request: the run's view, or the refusal (with the waiting run's id when a confirmation card refuses it).
/// </summary>
public sealed record OrchestrationStart(RunView? View, OrchestrationRefusal Refusal, Guid? WaitingRunId = null);
