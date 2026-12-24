// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Nodes;
using CogiArt.Common.Api.Mcp.Tools;

namespace CogiArt.Ratio.Tests.Orchestration;

/// <summary>
/// Dictor's order list as its source writes it (<c>McpViews.Summary</c>), for the tests of withheld entries. A marked entry has Dictor's
/// keys but more in them than Dictor would send: subject, question and origin hold <see cref="Secret"/>, and state, round and draft time
/// are its own, so a test sees whatever is let through.
/// </summary>
internal static class DraftListSample
{
    internal const string FirstOrder = "0b6f1c52-5d0f-4c1c-9b57-2f3f0f6f1a01";
    internal const string MarkedOrder = "0b6f1c52-5d0f-4c1c-9b57-2f3f0f6f1a02";
    internal const string LastOrder = "0b6f1c52-5d0f-4c1c-9b57-2f3f0f6f1a03";
    internal const string Secret = "Real-Name-Muster-4e1d";
    internal const string MarkedState = "MarkedState";
    internal const string MarkedDraft = "marked-draft-id";
    internal const string MarkedDraftTime = "2026-02-17T09:41:23Z";
    internal const string MarkedCreated = "2026-01-16T08:00:00.1234567Z";
    internal const string MarkedCreatedAnew = "2026-01-16T08:00:00Z";
    internal const int MarkedRound = 7341;

    internal static string Subject(string orderId) => "Subject of " + orderId;

    internal static JsonObject Plain(string orderId) => new()
    {
        ["orderId"] = orderId,
        ["subject"] = Subject(orderId),
        ["state"] = "AwaitingRelease",
        ["currentRound"] = 1,
        ["createdUtc"] = "2026-01-15T08:00:00Z",
        ["viaTool"] = "assistant",
        ["pendingQuestion"] = null,
        ["insertedValues"] = false,
        ["latestDraft"] = new JsonObject
        {
            ["draftId"] = "draft-of-" + orderId,
            ["round"] = 1,
            ["state"] = "AwaitingRelease",
            ["templateKey"] = "letter",
            ["format"] = "Docx",
            ["createdUtc"] = "2026-01-15T08:01:00Z",
            ["insertedValues"] = false,
        },
    };

    internal static JsonObject Marked(string orderId) => new()
    {
        ["orderId"] = orderId,
        ["subject"] = "Letter to " + Secret,
        ["state"] = MarkedState,
        ["currentRound"] = MarkedRound,
        ["createdUtc"] = MarkedCreated,
        ["viaTool"] = Secret,
        ["pendingQuestion"] = "Is " + Secret + " right?",
        ["insertedValues"] = true,
        ["latestDraft"] = new JsonObject
        {
            ["draftId"] = MarkedDraft,
            ["round"] = MarkedRound,
            ["state"] = MarkedState,
            ["templateKey"] = "letter",
            ["format"] = "Docx",
            ["createdUtc"] = MarkedDraftTime,
            ["insertedValues"] = true,
        },
    };

    internal static string Answer(params JsonNode?[] entries) => McpUntrustedFrame.Wrap(new JsonArray(entries)).ToJsonString();

    internal static string OneMarkedBetweenTwo() => Answer(Plain(FirstOrder), Marked(MarkedOrder), Plain(LastOrder));
}
