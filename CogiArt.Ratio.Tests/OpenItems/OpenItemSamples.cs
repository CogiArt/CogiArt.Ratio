// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Nodes;
using CogiArt.Common.Api.Mcp.Tools;
using CogiArt.Common.Api.McpClient.Run;
using CogiArt.Ratio.Tests.Orchestration;
using ModelContextProtocol.Protocol;

namespace CogiArt.Ratio.Tests.OpenItems;

/// <summary>Answers of Dictor's <c>list_drafts</c> and Auditus' <c>list_notes</c> and <c>get_note</c>, all invented.</summary>
internal static class OpenItemSamples
{
    internal static JsonObject Order(Guid id, string state, string? draft, string subject = "Offer")
    {
        var order = DraftListSample.Plain(id.ToString());
        order["state"] = state;
        order["subject"] = subject;
        order["latestDraft"] = draft is null ? null : new JsonObject { ["state"] = draft };
        return order;
    }

    internal static JsonObject Note(Guid id, string state = "Open", string? topic = "Reply to the offer", string? deadline = null, DateTime? received = null) => new()
    {
        ["id"] = id.ToString(),
        ["receivedUtc"] = (received ?? DateTime.UtcNow.AddDays(-1)).ToString("O"),
        ["subject"] = "Subject",
        ["topic"] = topic,
        ["expectedAction"] = "Answer",
        ["deadline"] = deadline,
        ["importance"] = 4,
        ["kind"] = "Request",
        ["state"] = state,
    };

    internal static JsonObject Notes(bool truncated, params JsonNode?[] items) => new()
    {
        ["count"] = items.Length,
        ["total"] = items.Length,
        ["truncated"] = truncated,
        ["items"] = new JsonArray(items),
    };

    internal static CallToolResult Answer(JsonNode data) => FakeAppPeer.Text(McpUntrustedFrame.Wrap(data).ToJsonString());

    /// <summary>The same answer as the library hands it to Ratio's code.</summary>
    internal static McpClientCallResult Result(JsonNode data, int maxChars = 64_000) =>
        new(McpClientCallOutcome.Ok, McpClientResultFrame.Build(Answer(data), "App", "tool", "Notice", maxChars), null, string.Empty);
}
