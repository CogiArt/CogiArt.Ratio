// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.McpClient.Run;

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// Decides the line a call without a call notice (<see cref="CallNotices"/>) gets in the conversation, from its metadata only: a
/// successful read says where Ratio looked (and whether entries of the list are missing, or that it was the weather, so that the source is named), every failed call says so (a write with one
/// kind, or its own when the app does not answer, a read by what went wrong; an outcome this version does not know counts as not asked), a successful write and a waiting or
/// declined call get none.
/// </summary>
public static class CallLines
{
    /// <param name="outcome">The end of the call</param>
    /// <param name="reads">True for a tool accepted as read-only</param>
    /// <param name="withheld">True when the answer was not given to the model (owner-inserted values)</param>
    /// <param name="working">True when the app still works on the answer</param>
    /// <param name="partlyWithheld">True when only some entries of the answer were not given to the model</param>
    /// <param name="weather">True when the answer is a forecast of Visus</param>
    public static CallLineKind? Of(
        McpClientCallOutcome outcome, bool reads, bool withheld, bool working, bool partlyWithheld = false, bool weather = false) => outcome switch
    {
        McpClientCallOutcome.RequiresConfirmation or McpClientCallOutcome.Declined => null,
        McpClientCallOutcome.Ok when withheld => CallLineKind.Withheld,
        McpClientCallOutcome.Ok when partlyWithheld => CallLineKind.PartlyWithheld,
        McpClientCallOutcome.Ok when working => CallLineKind.StillWorking,
        McpClientCallOutcome.Ok when weather => CallLineKind.WeatherLooked,
        McpClientCallOutcome.Ok => reads ? CallLineKind.Looked : null,
        McpClientCallOutcome.Unreachable or McpClientCallOutcome.Timeout or McpClientCallOutcome.ServerError when !reads => CallLineKind.NotReached,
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
