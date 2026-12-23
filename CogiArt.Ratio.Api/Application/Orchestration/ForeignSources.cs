// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Nodes;
using CogiArt.Common.Api.Mcp.Tools;
using CogiArt.Common.Api.McpClient.Run;

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// Decides from a result as the model gets it whether it brought foreign text into the conversation: only a successful call whose
/// frame holds at least one non-empty text. A declined, failed, withheld or unknown call has no such frame or another outcome. The
/// connection's name is the one the library wrote into the frame from the owner's connection, never a text of the server.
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
        if (modelResult[ToolResultForModel.OutcomeKey]?.GetValue<string>() != nameof(McpClientCallOutcome.Ok)
            || modelResult[ToolResultForModel.ResultKey] is not JsonObject frame
            || frame[McpClientResultFrame.SourceKey]?[McpClientResultFrame.ConnectionKey]?.GetValue<string>() is not { } connection
            || !BringsForeignText(connection)
            || frame[McpUntrustedFrame.DataKey] is not JsonArray data
            || !data.Any(HoldsText))
        {
            return null;
        }

        return new ForeignSource(connection, ResultDate.Of(frame));
    }

    private static bool HoldsText(JsonNode? node) => node switch
    {
        JsonObject value => !value.ContainsKey(McpClientResultFrame.OmittedKey) && value.Any(pair => HoldsText(pair.Value)),
        JsonArray items => items.Any(HoldsText),
        JsonValue leaf => leaf.TryGetValue<string>(out var text) && !string.IsNullOrWhiteSpace(text),
        _ => false,
    };
}
