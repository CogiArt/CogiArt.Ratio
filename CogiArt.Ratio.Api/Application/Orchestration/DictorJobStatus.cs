// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using System.Text.Json.Nodes;
using CogiArt.Common.Api.Mcp.Tools;
using CogiArt.Common.Api.McpClient.Run;
using CogiArt.Ratio.Api.Domain.Constants;

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// Reads from the library's result of a Dictor job tool whether the job still runs: an Ok result whose frame data holds Dictor's own
/// frame as JSON text (or the object itself) with <c>status: "working"</c> and a <c>jobId</c> that parses as a GUID. Only the GUID is
/// taken from the untrusted result; Ratio builds the result tool's arguments itself. Anything else is not working.
/// </summary>
public static class DictorJobStatus
{
    /// <param name="result">The library's result of a job tool call</param>
    public static Guid? WorkingJobId(McpClientCallResult result)
    {
        if (result.Outcome != McpClientCallOutcome.Ok || result.Content?[McpUntrustedFrame.DataKey] is not JsonArray items)
        {
            return null;
        }

        foreach (var item in items)
        {
            if (Working(Parse(item)) is { } jobId)
            {
                return jobId;
            }
        }

        return null;
    }

    /// <summary>True only when an Ok result says in so many words that the job is done.</summary>
    /// <param name="result">The result of a question about a job</param>
    public static bool IsDone(McpClientCallResult result) =>
        result.Outcome == McpClientCallOutcome.Ok && result.Content?[McpUntrustedFrame.DataKey] is JsonArray items
        && items.Any(item => StatusOf(Parse(item)) == DictorJobProtocol.StatusDone);

    private static string? StatusOf(JsonObject? frame) =>
        (frame?[McpUntrustedFrame.DataKey] as JsonObject ?? frame)?[DictorJobProtocol.StatusKey] is JsonValue state
        && state.GetValueKind() == JsonValueKind.String
            ? state.GetValue<string>()
            : null;

    private static JsonObject? Parse(JsonNode? item)
    {
        if (item is JsonObject value)
        {
            return value;
        }

        if (item is not JsonValue text || text.GetValueKind() != JsonValueKind.String)
        {
            return null;
        }

        try
        {
            return JsonNode.Parse(text.GetValue<string>()) as JsonObject;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static Guid? Working(JsonObject? frame)
    {
        var status = frame?[McpUntrustedFrame.DataKey] as JsonObject ?? frame;
        if (status?[DictorJobProtocol.StatusKey] is not JsonValue state || state.GetValueKind() != JsonValueKind.String
            || !string.Equals(state.GetValue<string>(), DictorJobProtocol.StatusWorking, StringComparison.Ordinal)
            || status[DictorJobProtocol.JobIdKey] is not JsonValue id || id.GetValueKind() != JsonValueKind.String)
        {
            return null;
        }

        return Guid.TryParse(id.GetValue<string>(), out var jobId) ? jobId : null;
    }
}
