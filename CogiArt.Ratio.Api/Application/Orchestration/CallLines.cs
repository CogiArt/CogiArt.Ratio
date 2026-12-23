// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.McpClient.Run;

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// Decides the line a call without a call notice (<see cref="CallNotices"/>) gets in the conversation, from its metadata only: a
/// successful read says where Ratio looked, every failed call says so (a write with one kind, a read by what went wrong; an outcome
/// this version does not know counts as not asked), a successful write and a waiting or declined call get none.
/// </summary>
public static class CallLines
{
    /// <param name="outcome">The end of the call</param>
    /// <param name="reads">True for a tool accepted as read-only</param>
    /// <param name="withheld">True when the answer was not given to the model (owner-inserted values)</param>
    /// <param name="working">True when the app still works on the answer</param>
    public static CallLineKind? Of(McpClientCallOutcome outcome, bool reads, bool withheld, bool working) => outcome switch
    {
        McpClientCallOutcome.RequiresConfirmation or McpClientCallOutcome.Declined => null,
        McpClientCallOutcome.Ok when withheld => CallLineKind.Withheld,
        McpClientCallOutcome.Ok when working => CallLineKind.StillWorking,
        McpClientCallOutcome.Ok => reads ? CallLineKind.Looked : null,
        _ when !reads => CallLineKind.WriteFailed,
        McpClientCallOutcome.ToolError => CallLineKind.AnswerError,
        McpClientCallOutcome.Unreachable or McpClientCallOutcome.Timeout or McpClientCallOutcome.ServerError
            or McpClientCallOutcome.ProtocolError or McpClientCallOutcome.Redirected or McpClientCallOutcome.AddressRefused
            or McpClientCallOutcome.Busy or McpClientCallOutcome.OutcomeUnknown => CallLineKind.NoAnswer,
        McpClientCallOutcome.Unauthorized or McpClientCallOutcome.TokenUnreadable or McpClientCallOutcome.ConnectionDisabled =>
            CallLineKind.NoAccess,
        _ => CallLineKind.NotAsked,
    };
}
