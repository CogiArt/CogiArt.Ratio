// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using System.Text.Json.Nodes;
using Klacks.Common.Api.Mcp.Tools;
using Klacks.Common.Api.McpClient.Run;
using Klacks.Regista.Api.Domain.Constants;

namespace Klacks.Regista.Api.Application.Orchestration;

/// <summary>
/// Reads from the library's result of a Pennino job tool whether the job still runs: an Ok result whose frame data holds Pennino's own
/// frame as JSON text (or the object itself) with <c>status: "working"</c> and a <c>jobId</c> that parses as a GUID. Only the GUID is
/// taken from the untrusted result; Regista builds the result tool's arguments itself. Anything else is not working.
/// </summary>
public static class PenninoJobStatus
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
        if (status?[PenninoJobProtocol.StatusKey] is not JsonValue state || state.GetValueKind() != JsonValueKind.String
            || !string.Equals(state.GetValue<string>(), PenninoJobProtocol.StatusWorking, StringComparison.Ordinal)
            || status[PenninoJobProtocol.JobIdKey] is not JsonValue id || id.GetValueKind() != JsonValueKind.String)
        {
            return null;
        }

        return Guid.TryParse(id.GetValue<string>(), out var jobId) ? jobId : null;
    }
}
