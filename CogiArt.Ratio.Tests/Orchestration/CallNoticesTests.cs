// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Nodes;
using CogiArt.Common.Api.McpClient.Remote;
using CogiArt.Common.Api.McpClient.Run;
using CogiArt.Ratio.Api.Application.Orchestration;
using Shouldly;

namespace CogiArt.Ratio.Tests.Orchestration;

/// <summary>
/// The owner's notices about writing calls: which end of a confirmed call or of a model call gets which notice (never one for a result,
/// a decline or an expired library run), an outcome this version does not know counts as unknown, and what an exception of a confirmed
/// call means (only a cancellation before the send while the run is cancelled is "not run").
/// </summary>
[TestFixture]
public class CallNoticesTests
{
    private const string App = "Dictor";
    private const string Tool = "create_draft";

    private static readonly PendingConfirmationView Card = new(Guid.NewGuid(), App, Tool, null, "{}", DateTime.UtcNow);

    [TestCase(McpClientCallOutcome.OutcomeUnknown, CallNoticeKind.OutcomeUnknown)]
    [TestCase(McpClientCallOutcome.PendingNotFound, CallNoticeKind.NewConfirmationNeeded)]
    [TestCase(McpClientCallOutcome.ProtocolError, CallNoticeKind.Refused)]
    [TestCase(McpClientCallOutcome.Unauthorized, CallNoticeKind.Refused)]
    [TestCase(McpClientCallOutcome.Unreachable, CallNoticeKind.NotReached)]
    [TestCase(McpClientCallOutcome.Timeout, CallNoticeKind.NotReached)]
    [TestCase(McpClientCallOutcome.ServerError, CallNoticeKind.NotReached)]
    [TestCase(McpClientCallOutcome.ToolChanged, CallNoticeKind.NotSent)]
    [TestCase(McpClientCallOutcome.ConnectionDisabled, CallNoticeKind.NotSent)]
    [TestCase((McpClientCallOutcome)99, CallNoticeKind.OutcomeUnknown)]
    public void A_confirmed_call_that_ended_without_a_result_gets_its_notice(McpClientCallOutcome outcome, CallNoticeKind expected)
    {
        var notice = CallNotices.OfDecision(Card, new OwnerDecisionOutcome(true, Result(outcome), ConfirmationInterruption.None));

        notice.ShouldBe(new CallNoticeView(expected, App, Tool));
    }

    [TestCase(McpClientCallOutcome.Ok)]
    [TestCase(McpClientCallOutcome.ToolError)]
    public void A_confirmed_call_with_a_result_gets_no_notice(McpClientCallOutcome outcome)
    {
        CallNotices.OfDecision(Card, new OwnerDecisionOutcome(true, Result(outcome), ConfirmationInterruption.None)).ShouldBeNull();
    }

    [Test]
    public void A_decline_and_an_expired_library_run_get_no_notice()
    {
        CallNotices.OfDecision(Card, new OwnerDecisionOutcome(false, null, ConfirmationInterruption.None)).ShouldBeNull();
        CallNotices.OfDecision(Card, new OwnerDecisionOutcome(true, null, ConfirmationInterruption.None)).ShouldBeNull();
    }

    [TestCase(ConfirmationInterruption.NotSent, CallNoticeKind.NewConfirmationNeeded)]
    [TestCase(ConfirmationInterruption.MayHaveRun, CallNoticeKind.OutcomeUnknown)]
    public void An_interrupted_confirmed_call_gets_its_notice(ConfirmationInterruption interruption, CallNoticeKind expected)
    {
        CallNotices.OfDecision(Card, new OwnerDecisionOutcome(true, null, interruption)).ShouldBe(new CallNoticeView(expected, App, Tool));
    }

    [Test]
    public void The_notice_of_an_unknown_outcome_names_the_connection_the_library_reports()
    {
        var result = new McpClientCallResult(McpClientCallOutcome.OutcomeUnknown, null, null, "text", "Dictor renamed");

        CallNotices.OfDecision(Card, new OwnerDecisionOutcome(true, result, ConfirmationInterruption.None))!.App.ShouldBe("Dictor renamed");
        CallNotices.OfCall(App, Tool, result)!.App.ShouldBe("Dictor renamed");
    }

    [TestCase(McpClientCallOutcome.RepeatedWriteRefused, CallNoticeKind.RepeatedWriteRefused)]
    [TestCase(McpClientCallOutcome.OutcomeUnknown, CallNoticeKind.OutcomeUnknown)]
    public void A_model_call_gets_a_notice_for_a_refused_repeat_or_an_unknown_outcome(McpClientCallOutcome outcome, CallNoticeKind expected)
    {
        CallNotices.OfCall(App, Tool, Result(outcome)).ShouldBe(new CallNoticeView(expected, App, Tool));
    }

    [TestCase(McpClientCallOutcome.Ok)]
    [TestCase(McpClientCallOutcome.ToolOff)]
    [TestCase(McpClientCallOutcome.ProtocolError)]
    public void Other_ends_of_a_model_call_get_no_notice(McpClientCallOutcome outcome)
    {
        CallNotices.OfCall(App, Tool, Result(outcome)).ShouldBeNull();
    }

    [Test]
    public void Only_a_cancellation_before_the_send_while_the_run_is_cancelled_means_not_run()
    {
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();

        ConfirmationInterruptions.Of(new OperationCanceledException(), cancelled.Token).ShouldBe(ConfirmationInterruption.NotSent);
        ConfirmationInterruptions.Of(new TaskCanceledException(), cancelled.Token).ShouldBe(ConfirmationInterruption.NotSent);
        ConfirmationInterruptions.Of(new McpClientCallAbortedAfterSendException(1, new IOException(), cancelled.Token), cancelled.Token)
            .ShouldBe(ConfirmationInterruption.MayHaveRun);
        ConfirmationInterruptions.Of(new OperationCanceledException(), CancellationToken.None).ShouldBe(ConfirmationInterruption.MayHaveRun);
        ConfirmationInterruptions.Of(new InvalidOperationException(), cancelled.Token).ShouldBe(ConfirmationInterruption.MayHaveRun);
    }

    private static McpClientCallResult Result(McpClientCallOutcome outcome) =>
        new(outcome, outcome is McpClientCallOutcome.Ok or McpClientCallOutcome.ToolError ? new JsonObject() : null, null, "text");
}
