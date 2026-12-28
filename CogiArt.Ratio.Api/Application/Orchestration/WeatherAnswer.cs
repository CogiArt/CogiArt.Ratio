// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using System.Text.Json.Nodes;
using CogiArt.Common.Api.Mcp.Tools;
using CogiArt.Common.Api.McpClient.Run;
using CogiArt.Ratio.Api.Domain.Constants;

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// Reads from the result of <see cref="VisusConnection.GetWeather"/> only whether a forecast came back: an Ok result whose frame holds
/// Visus's own frame with <c>status: "ready"</c>. Nothing else is taken from the untrusted answer; one that cannot be read is no forecast.
/// </summary>
public static class WeatherAnswer
{
    /// <param name="result">The library's result of the call</param>
    public static bool HoldsForecast(McpClientCallResult result) =>
        result.Outcome == McpClientCallOutcome.Ok
        && result.Content?[McpUntrustedFrame.DataKey] is JsonArray items
        && items.Any(item => DictorJobStatus.Safely(() => Status(item)) == VisusConnection.StatusReady);

    private static string? Status(JsonNode? item) =>
        item is JsonValue text && text.GetValueKind() == JsonValueKind.String
        && (JsonNode.Parse(text.GetValue<string>()) as JsonObject)?[McpUntrustedFrame.DataKey] is JsonObject data
        && data[VisusConnection.StatusKey] is JsonValue status && status.GetValueKind() == JsonValueKind.String
            ? status.GetValue<string>()
            : null;
}
