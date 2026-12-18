// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Regista.Api.Application.Orchestration;

/// <summary>
/// The state of one run as the UI gets it: status, stop reason, the conversation, the calls waiting for the owner and the notices about
/// missing connections.
/// </summary>
public sealed record RunView(
    Guid Id, OrchestrationRunStatus Status, OrchestrationStopReason StopReason, IReadOnlyList<RunMessageView> Messages,
    IReadOnlyList<PendingConfirmationView> Pending, IReadOnlyList<ConnectionNotice> Notices);
