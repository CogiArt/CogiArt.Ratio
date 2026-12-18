// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Regista.Api.Presentation.Constants;

/// <summary>
/// The owner's routes of the orchestration: start a run, read a run (from a message cursor on), cancel a run, and decide on a waiting
/// tool call (the only route that confirms).
/// </summary>
public static class RunRoutes
{
    public const string Runs = "api/runs";
    public const string Run = "api/runs/{runId:guid}";
    public const string Cancel = "api/runs/{runId:guid}/cancel";
    public const string Confirmation = "api/runs/{runId:guid}/confirmations/{pendingId:guid}";
    public const int MaxBodyBytes = 64 * 1024;
    public const string NoStore = "no-store";
    public const string MessageInvalidTitle = "The message is empty or too long.";
    public const string BodyInvalidTitle = "The request body is not valid.";
    public const string BusyTitle = "Another request of yours is still working.";
}
