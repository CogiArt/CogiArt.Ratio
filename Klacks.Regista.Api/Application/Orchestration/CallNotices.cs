// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.McpClient.Run;

namespace Klacks.Regista.Api.Application.Orchestration;

/// <summary>
/// Decides which writing calls of a run the owner gets a notice for (<see cref="CallNoticeView"/>). A confirmed call: unknown outcome
/// (the library's <see cref="McpClientCallOutcome.OutcomeUnknown"/>, an interruption after which it may have run, or an outcome this
/// version does not know), not run with its confirmation used up (cancelled before it left Regista, or expired), or not run because it
/// was refused or did not reach the app (the outcomes the library gives a write only when it did not leave Regista or was refused). A
/// call of the model: the library refused an identical write of the run, or its outcome is unknown.
/// </summary>
public static class CallNotices
{
    private static readonly HashSet<McpClientCallOutcome> NotRun =
    [
        McpClientCallOutcome.ToolUnknown, McpClientCallOutcome.ToolOff, McpClientCallOutcome.ToolChanged,
        McpClientCallOutcome.ConnectionDisabled, McpClientCallOutcome.CallBudgetExceeded, McpClientCallOutcome.Busy,
        McpClientCallOutcome.RepeatedWriteRefused, McpClientCallOutcome.ArgumentsTooLarge, McpClientCallOutcome.ArgumentsInvalid,
        McpClientCallOutcome.SecretInArguments, McpClientCallOutcome.Unauthorized, McpClientCallOutcome.Unreachable,
        McpClientCallOutcome.AddressRefused, McpClientCallOutcome.Redirected, McpClientCallOutcome.Timeout,
        McpClientCallOutcome.ResponseTooLarge, McpClientCallOutcome.ProtocolError, McpClientCallOutcome.ServerError,
        McpClientCallOutcome.Declined, McpClientCallOutcome.TokenUnreadable, McpClientCallOutcome.TooManyPendingCalls,
        McpClientCallOutcome.ServerChanged,
    ];

    /// <param name="pending">The confirmation card the owner decided on</param>
    /// <param name="decision">The decision and what it came to</param>
    public static CallNoticeView? OfDecision(PendingConfirmationView pending, OwnerDecisionOutcome decision) =>
        KindOf(decision) is { } kind ? new CallNoticeView(kind, decision.Result?.ConnectionName ?? pending.ConnectionName, pending.ToolName) : null;

    /// <param name="app">The connection (app) the model's call went to</param>
    /// <param name="tool">The tool's name in that app</param>
    /// <param name="result">The library's result of the call</param>
    public static CallNoticeView? OfCall(string app, string tool, McpClientCallResult result) => result.Outcome switch
    {
        McpClientCallOutcome.RepeatedWriteRefused => new CallNoticeView(CallNoticeKind.RepeatedWriteRefused, app, tool),
        McpClientCallOutcome.OutcomeUnknown => new CallNoticeView(CallNoticeKind.OutcomeUnknown, result.ConnectionName ?? app, tool),
        _ => null,
    };

    private static CallNoticeKind? KindOf(OwnerDecisionOutcome decision)
    {
        if (!decision.Approved)
        {
            return null;
        }

        if (decision.Interruption != ConfirmationInterruption.None)
        {
            return decision.Interruption == ConfirmationInterruption.NotSent ? CallNoticeKind.NewConfirmationNeeded : CallNoticeKind.OutcomeUnknown;
        }

        return decision.Result?.Outcome switch
        {
            null or McpClientCallOutcome.Ok or McpClientCallOutcome.ToolError or McpClientCallOutcome.RequiresConfirmation => null,
            McpClientCallOutcome.PendingNotFound => CallNoticeKind.NewConfirmationNeeded,
            { } outcome when NotRun.Contains(outcome) => CallNoticeKind.Refused,
            _ => CallNoticeKind.OutcomeUnknown,
        };
    }
}
