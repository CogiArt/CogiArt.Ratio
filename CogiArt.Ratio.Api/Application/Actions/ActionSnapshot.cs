// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.Orchestration;

namespace CogiArt.Ratio.Api.Application.Actions;

/// <summary>What of a run's record is not stored yet.</summary>
/// <param name="Status">The run's status</param>
/// <param name="StopReason">Why it stopped</param>
/// <param name="Writes">The new and changed calls</param>
public sealed record ActionSnapshot(OrchestrationRunStatus Status, OrchestrationStopReason StopReason, IReadOnlyList<ActionWrite> Writes);
