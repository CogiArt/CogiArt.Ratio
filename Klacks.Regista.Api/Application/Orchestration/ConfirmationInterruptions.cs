// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.McpClient.Remote;

namespace Klacks.Regista.Api.Application.Orchestration;

/// <summary>
/// Tells what an exception of a confirmed call means. The library returns a write cancelled after it left Regista as OutcomeUnknown and
/// throws only a cancellation from before that; so a cancellation (other than the library's after-send abort) while the run's own
/// cancellation is set means the call did not run. Every other exception may have let it run (the safe side).
/// </summary>
public static class ConfirmationInterruptions
{
    /// <param name="exception">What the confirmed call threw</param>
    /// <param name="runCancellation">The run's cancellation the call ran under</param>
    public static ConfirmationInterruption Of(Exception exception, CancellationToken runCancellation) =>
        exception is OperationCanceledException and not McpClientCallAbortedAfterSendException && runCancellation.IsCancellationRequested
            ? ConfirmationInterruption.NotSent
            : ConfirmationInterruption.MayHaveRun;
}
