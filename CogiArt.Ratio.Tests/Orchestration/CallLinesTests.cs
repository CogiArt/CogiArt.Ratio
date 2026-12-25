// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.McpClient.Run;
using CogiArt.Ratio.Api.Application.Orchestration;
using Shouldly;

namespace CogiArt.Ratio.Tests.Orchestration;

/// <summary>
/// Which end of a call without a call notice gets which line in the conversation: a successful read says where Ratio looked, every
/// failed call gets a line (every outcome the library knows, and any it does not), a successful write and a waiting or declined call
/// get none.
/// </summary>
[TestFixture]
public class CallLinesTests
{
    [TestCase(McpClientCallOutcome.ToolError, CallLineKind.AnswerError)]
    [TestCase(McpClientCallOutcome.Unreachable, CallLineKind.NoAnswer)]
    [TestCase(McpClientCallOutcome.Timeout, CallLineKind.NoAnswer)]
    [TestCase(McpClientCallOutcome.ServerError, CallLineKind.NoAnswer)]
    [TestCase(McpClientCallOutcome.ProtocolError, CallLineKind.NoAnswer)]
    [TestCase(McpClientCallOutcome.Redirected, CallLineKind.NoAnswer)]
    [TestCase(McpClientCallOutcome.AddressRefused, CallLineKind.NoAnswer)]
    [TestCase(McpClientCallOutcome.Busy, CallLineKind.NoAnswer)]
    [TestCase(McpClientCallOutcome.Unauthorized, CallLineKind.NoAccess)]
    [TestCase(McpClientCallOutcome.TokenUnreadable, CallLineKind.NoAccess)]
    [TestCase(McpClientCallOutcome.ConnectionDisabled, CallLineKind.NoAccess)]
    [TestCase(McpClientCallOutcome.ToolOff, CallLineKind.NotAsked)]
    [TestCase(McpClientCallOutcome.ResponseTooLarge, CallLineKind.NotAsked)]
    public void A_failed_read_says_what_is_missing(McpClientCallOutcome outcome, CallLineKind expected) =>
        CallLines.Of(outcome, reads: true, withheld: false, working: false).ShouldBe(expected);

    [Test]
    public void Every_failed_call_has_a_line_reading_or_writing_also_an_outcome_this_version_does_not_know()
    {
        var silent = new[] { McpClientCallOutcome.Ok, McpClientCallOutcome.RequiresConfirmation, McpClientCallOutcome.Declined };
        foreach (var outcome in Enum.GetValues<McpClientCallOutcome>().Except(silent).Append((McpClientCallOutcome)999))
        {
            CallLines.Of(outcome, reads: true, withheld: false, working: false).ShouldNotBeNull(outcome.ToString());
            var written = outcome is McpClientCallOutcome.Unreachable or McpClientCallOutcome.Timeout or McpClientCallOutcome.ServerError
                ? CallLineKind.NotReached
                : CallLineKind.WriteFailed;
            CallLines.Of(outcome, reads: false, withheld: false, working: false).ShouldBe(written, outcome.ToString());
        }
    }

    [Test]
    public void A_successful_read_says_where_ratio_looked_and_a_successful_write_says_nothing()
    {
        CallLines.Of(McpClientCallOutcome.Ok, reads: true, withheld: false, working: false).ShouldBe(CallLineKind.Looked);
        CallLines.Of(McpClientCallOutcome.Ok, reads: false, withheld: false, working: false).ShouldBeNull();
        CallLines.Of(McpClientCallOutcome.RequiresConfirmation, reads: false, withheld: false, working: false).ShouldBeNull();
        CallLines.Of(McpClientCallOutcome.Declined, reads: false, withheld: false, working: false).ShouldBeNull();
    }

    [Test]
    public void A_withheld_or_unfinished_answer_is_not_told_as_looked()
    {
        CallLines.Of(McpClientCallOutcome.Ok, reads: true, withheld: true, working: false).ShouldBe(CallLineKind.Withheld);
        CallLines.Of(McpClientCallOutcome.Ok, reads: false, withheld: false, working: true).ShouldBe(CallLineKind.StillWorking);
    }

    [Test]
    public void An_answer_without_some_of_its_entries_has_a_line_of_its_own_and_a_wholly_withheld_one_keeps_its_line()
    {
        CallLines.Of(McpClientCallOutcome.Ok, reads: true, withheld: false, working: false, partlyWithheld: true).ShouldBe(CallLineKind.PartlyWithheld);
        CallLines.Of(McpClientCallOutcome.Ok, reads: true, withheld: true, working: false, partlyWithheld: true).ShouldBe(CallLineKind.Withheld);
        ((int)CallLineKind.PartlyWithheld).ShouldBe(9);
    }
}
