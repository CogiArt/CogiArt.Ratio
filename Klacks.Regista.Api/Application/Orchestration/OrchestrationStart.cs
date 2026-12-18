// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Regista.Api.Application.Orchestration;

/// <summary>
/// The answer to a run request: the run's view, or the refusal.
/// </summary>
public sealed record OrchestrationStart(RunView? View, OrchestrationRefusal Refusal);
