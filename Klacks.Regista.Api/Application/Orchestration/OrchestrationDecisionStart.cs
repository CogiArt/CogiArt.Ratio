// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Regista.Api.Application.Orchestration;

/// <summary>
/// The start of an owner decision: the lease, or the refusal.
/// </summary>
public sealed record OrchestrationDecisionStart(OrchestrationDecisionLease? Lease, OrchestrationRefusal Refusal);
