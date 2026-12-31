// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Nodes;
using CogiArt.Common.Api.Mcp.Tools;
using CogiArt.Common.Api.McpClient.Run;
using CogiArt.Ratio.Api.Domain.Constants;

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// Reads which note a <c>get_note</c> call of Auditus gave: only the id of an Ok, uncut answer that is no error, as a GUID in
/// canonical lower-case form. Anything else, a note that is not there included, comes to nothing.
/// </summary>
public static class AuditusNoteAnswer
{
    /// <param name="result">The library's final result of the call</param>
    public static string? NoteId(McpClientCallResult result)
    {
        if (result.Outcome != McpClientCallOutcome.Ok || result.Content is not { } frame
            || !IsFalse(frame[McpClientResultFrame.IsErrorKey]) || !IsFalse(frame[McpClientResultFrame.TruncatedKey])
            || frame[McpUntrustedFrame.DataKey] is not JsonArray { Count: 1 } blocks)
        {
            return null;
        }

        return DictorJobStatus.Safely(() => Canonical(Text((JsonNode.Parse(Text(blocks[0]) ?? string.Empty) as JsonObject)
            ?[McpUntrustedFrame.DataKey]?[AuditusWeb.NoteIdKey])));
    }

    private static string? Canonical(string? id) =>
        id is not null && Guid.TryParseExact(id, AuditusWeb.NoteIdFormat, out var parsed)
        && string.Equals(parsed.ToString(AuditusWeb.NoteIdFormat), id, StringComparison.Ordinal)
            ? id
            : null;

    private static bool IsFalse(JsonNode? node) => node is JsonValue value && value.GetValueKind() == System.Text.Json.JsonValueKind.False;

    private static string? Text(JsonNode? node) =>
        node is JsonValue value && value.GetValueKind() == System.Text.Json.JsonValueKind.String ? value.GetValue<string>() : null;
}
