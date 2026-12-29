// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.McpClient.Run;
using CogiArt.Ratio.Api.Application.Orchestration;

namespace CogiArt.Ratio.Api.Application.Actions;

/// <summary>
/// What a library outcome means for the record: an outcome this version does not know may have run. For a write the library names a
/// failure of the transport only when the call did not run (else it says outcome unknown); a reading call that failed on the way may
/// have been carried out by the other app.
/// </summary>
public static class ActionOutcomes
{
    public static ActionCallOutcome Of(McpClientCallOutcome outcome, bool reads) => outcome switch
    {
        McpClientCallOutcome.Unreachable or McpClientCallOutcome.Timeout or McpClientCallOutcome.ServerError
            or McpClientCallOutcome.ProtocolError or McpClientCallOutcome.ResponseTooLarge when reads => ActionCallOutcome.MayHaveRun,
        McpClientCallOutcome.Ok => ActionCallOutcome.Done,
        McpClientCallOutcome.ToolError => ActionCallOutcome.AnsweredWithError,
        McpClientCallOutcome.RequiresConfirmation => ActionCallOutcome.Waiting,
        _ => CallNotices.DidNotRun(outcome) ? ActionCallOutcome.NotRun : ActionCallOutcome.MayHaveRun,
    };
}
