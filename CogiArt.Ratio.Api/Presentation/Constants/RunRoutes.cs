// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Presentation.Constants;

/// <summary>
/// The owner's routes of the orchestration: start a run, read a run (from a message cursor on), cancel a run, list the conversations, name and close the current
/// conversation, and decide on a waiting
/// tool call (the only route that confirms).
/// </summary>
public static class RunRoutes
{
    public const string Runs = "api/runs";
    public const string Run = "api/runs/{runId:guid}";
    public const string Readiness = "api/readiness";
    public const string Current = "api/runs/current";
    public const string Conversations = "api/conversations";
    public const string Conversation = "api/conversations/{conversationId:guid}";
    public const string ConversationAboutMe = "api/conversations/{conversationId:guid}/about-me";
    public const string CloseCurrent = "api/runs/current/close";
    public const string Cancel = "api/runs/{runId:guid}/cancel";
    public const string Confirmation = "api/runs/{runId:guid}/confirmations/{pendingId:guid}";
    public const int MaxBodyBytes = 64 * 1024;
    public const string NoStore = "no-store";
    public const string MessageInvalidTitle = "The message is empty or too long.";
    public const string BodyInvalidTitle = "The request body is not valid.";
    public const string OwnPageTitle = "This is done on Ratio's own page.";
    public const string BusyTitle = "Another request of yours is still working.";
    public const string ConfirmationWaitingTitle = "A confirmation card waits for your decision.";
    public const string ConfirmationWaitingCode = "ConfirmationWaiting";
    public const string ProblemCodeKey = "code";
    public const string WaitingRunIdKey = "waitingRunId";
}
