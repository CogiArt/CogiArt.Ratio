// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Nodes;
using CogiArt.Common.Api.Mcp.Tools;
using CogiArt.Common.Api.McpClient.Run;

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// Decides from a result as the model gets it whether it brought foreign text into the conversation: a call that was run, successful
/// or answered with an error, whose frame carries content of the server. A declined, refused, withheld or unknown call has no such
/// frame or another outcome. In doubt the answer is yes: only the library's own note of an omitted block and empty content do not
/// count. The connection's name is the one the library wrote into the frame from the owner's connection, never a text of the server.
/// </summary>
public static class ForeignSources
{
    /// <summary>
    /// The one place that decides which connections bring foreign text: today every one, without a switch and without an exception.
    /// </summary>
    /// <param name="connection">The connection's name as the owner gave it</param>
    public static bool BringsForeignText(string connection) => true;

    /// <param name="modelResult">The result of one call as built by <see cref="ToolResultForModel"/></param>
    public static ForeignSource? Of(JsonObject modelResult)
    {
        if (modelResult[ToolResultForModel.OutcomeKey]?.GetValue<string>() is not (nameof(McpClientCallOutcome.Ok) or nameof(McpClientCallOutcome.ToolError))
            || modelResult[ToolResultForModel.ResultKey] is not JsonObject frame
            || frame[McpClientResultFrame.SourceKey]?[McpClientResultFrame.ConnectionKey]?.GetValue<string>() is not { } connection
            || !BringsForeignText(connection)
            || frame[McpUntrustedFrame.DataKey] is not JsonArray data
            || !data.Any(IsServerContent))
        {
            return null;
        }

        return new ForeignSource(connection, ResultDate.Of(frame));
    }

    // The blocks of the data array are written by the library; what is inside structured content is named by the server.
    private static bool IsServerContent(JsonNode? block) => block switch
    {
        JsonObject value when value.ContainsKey(McpClientResultFrame.OmittedKey) => false,
        JsonObject value when value.TryGetPropertyValue(McpClientResultFrame.StructuredKey, out var structured) => !IsEmpty(structured),
        _ => !IsEmpty(block),
    };

    private static bool IsEmpty(JsonNode? node) => node switch
    {
        null => true,
        JsonObject value => value.Count == 0,
        JsonArray items => items.Count == 0,
        JsonValue leaf => leaf.TryGetValue<string>(out var text) && string.IsNullOrWhiteSpace(text),
        _ => false,
    };
}
