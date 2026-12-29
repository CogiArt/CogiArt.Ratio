// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.McpClient.Run;

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// Decides which writing calls of a run the owner gets a notice for (<see cref="CallNoticeView"/>). A confirmed call: unknown outcome
/// (the library's <see cref="McpClientCallOutcome.OutcomeUnknown"/>, an interruption after which it may have run, or an outcome this
/// version does not know), not run with its confirmation used up (cancelled before it left Ratio, or expired), or not run (the outcomes the library
/// gives a write only when it did not leave Ratio or was refused): refused by the app, the app does not answer, or not sent by Ratio. A
/// call of the model: the library refused an identical write of the run, or its outcome is unknown.
/// </summary>
public static class CallNotices
{
    private static readonly HashSet<McpClientCallOutcome> Refused =
    [
        McpClientCallOutcome.Unauthorized, McpClientCallOutcome.ProtocolError,
    ];

    private static readonly HashSet<McpClientCallOutcome> NotReached =
    [
        McpClientCallOutcome.Unreachable, McpClientCallOutcome.Timeout, McpClientCallOutcome.ServerError,
    ];

    private static readonly HashSet<McpClientCallOutcome> NotSent =
    [
        McpClientCallOutcome.ToolUnknown, McpClientCallOutcome.ToolOff, McpClientCallOutcome.ToolChanged,
        McpClientCallOutcome.ConnectionDisabled, McpClientCallOutcome.CallBudgetExceeded, McpClientCallOutcome.Busy,
        McpClientCallOutcome.RepeatedWriteRefused, McpClientCallOutcome.ArgumentsTooLarge, McpClientCallOutcome.ArgumentsInvalid,
        McpClientCallOutcome.SecretInArguments, McpClientCallOutcome.AddressRefused, McpClientCallOutcome.Redirected,
        McpClientCallOutcome.ResponseTooLarge, McpClientCallOutcome.Declined, McpClientCallOutcome.TokenUnreadable,
        McpClientCallOutcome.TooManyPendingCalls, McpClientCallOutcome.ServerChanged,
    ];

    /// <summary>True for an outcome the library gives a call only when it did not run.</summary>
    public static bool DidNotRun(McpClientCallOutcome outcome) =>
        Refused.Contains(outcome) || NotReached.Contains(outcome) || NotSent.Contains(outcome)
        || outcome is McpClientCallOutcome.PendingNotFound or McpClientCallOutcome.PollNotAllowed or McpClientCallOutcome.NoRunningJob;

    /// <param name="pending">The confirmation card the owner decided on</param>
    /// <param name="decision">The decision and what it came to</param>
    public static CallNoticeView? OfDecision(PendingConfirmationView pending, OwnerDecisionOutcome decision) =>
        KindOf(decision) is { } kind
            ? new CallNoticeView(
                pending.Plain?.Template == ConfirmationTemplate.VisusSearch ? OfSearch(kind, decision.Result?.Outcome) : kind,
                decision.Result?.ConnectionName ?? pending.ConnectionName, pending.ToolName)
            : null;

    /// <param name="app">The connection (app) the model's call went to</param>
    /// <param name="tool">The tool's name in that app</param>
    /// <param name="result">The library's result of the call</param>
    /// <param name="search">True for the search of a Visus connection: its own sentences, which speak of no change in the app</param>
    public static CallNoticeView? OfCall(string app, string tool, McpClientCallResult result, bool search = false) => result.Outcome switch
    {
        McpClientCallOutcome.RepeatedWriteRefused => new CallNoticeView(
            search ? CallNoticeKind.SearchRepeatRefused : CallNoticeKind.RepeatedWriteRefused, app, tool),
        McpClientCallOutcome.OutcomeUnknown => new CallNoticeView(
            search ? CallNoticeKind.SearchUnknown : CallNoticeKind.OutcomeUnknown, result.ConnectionName ?? app, tool),
        _ => null,
    };

    private static CallNoticeKind OfSearch(CallNoticeKind kind, McpClientCallOutcome? outcome) =>
        kind == CallNoticeKind.OutcomeUnknown || outcome is McpClientCallOutcome.Timeout or McpClientCallOutcome.ServerError
            ? CallNoticeKind.SearchUnknown
            : kind;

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
            { } outcome when Refused.Contains(outcome) => CallNoticeKind.Refused,
            { } outcome when NotReached.Contains(outcome) => CallNoticeKind.NotReached,
            { } outcome when NotSent.Contains(outcome) => CallNoticeKind.NotSent,
            _ => CallNoticeKind.OutcomeUnknown,
        };
    }
}
