// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using System.Text.Json.Nodes;
using CogiArt.Common.Api.Core.Text;
using CogiArt.Common.Api.Mcp.Tools;
using CogiArt.Common.Api.McpClient.Run;
using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Domain.Constants;

namespace CogiArt.Ratio.Api.Application.OpenItems;

/// <summary>
/// Opens the frames around an app's answer for Ratio's own code: the data of an answer that is Ok, no error and not cut; anything else is null,
/// so it counts as not read. Texts are cut to one visible line, never through a placeholder or a character.
/// </summary>
internal static class UntrustedAnswer
{
    private const string Ellipsis = "…";

    private static readonly JsonDocumentOptions Strict = new() { AllowDuplicateProperties = false };

    /// <summary>True when the app answered but its answer was too long: cut by Ratio's own library or by the app's.</summary>
    /// <param name="result">The end of the call</param>
    internal static bool WasCut(McpClientCallResult result) =>
        result is { Outcome: McpClientCallOutcome.Ok, Content: { } frame }
        && IsFalse(frame[McpClientResultFrame.IsErrorKey])
        && frame[McpUntrustedFrame.DataKey] is JsonArray { Count: 1 } blocks
        && Text(blocks[0]) is { } text
        && (!IsFalse(frame[McpClientResultFrame.TruncatedKey]) || text.EndsWith(McpToolTexts.Truncated.Trim(), StringComparison.Ordinal));

    /// <param name="result">The end of the call</param>
    internal static JsonNode? DataOf(McpClientCallResult result)
    {
        if (result is not { Outcome: McpClientCallOutcome.Ok, Content: { } frame }
            || !IsFalse(frame[McpClientResultFrame.IsErrorKey])
            || !IsFalse(frame[McpClientResultFrame.TruncatedKey])
            || frame[McpUntrustedFrame.DataKey] is not JsonArray { Count: 1 } blocks
            || Text(blocks[0]) is not { } text)
        {
            return null;
        }

        try
        {
            return (JsonNode.Parse(text, documentOptions: Strict) as JsonObject)?[McpUntrustedFrame.DataKey];
        }
        catch (JsonException)
        {
            return null;
        }
    }

    internal static string? Text(JsonNode? node) =>
        node is JsonValue value && value.GetValueKind() == JsonValueKind.String ? value.GetValue<string>() : null;

    internal static Guid? Id(JsonNode? node) => Guid.TryParse(Text(node), out var id) ? id : null;

    internal static bool IsFalse(JsonNode? node) => node is JsonValue value && value.GetValueKind() == JsonValueKind.False;

    /// <summary>The text as one visible line, or null when nothing of it is left.</summary>
    /// <param name="node">The text of the app</param>
    internal static string? Line(JsonNode? node)
    {
        var line = TextSanitizer.Clean(
            TextSanitizer.RemoveFormatCharacters(Text(node)), OpenItemLimits.TextMaxChars * 2, allowLineBreaks: false).Trim();
        if (line.Length > OpenItemLimits.TextMaxChars)
        {
            var end = ReadableNames.CutBefore(line, OpenItemLimits.TextMaxChars - 1);
            line = line[..(end > 0 && char.IsHighSurrogate(line[end - 1]) ? end - 1 : end)].TrimEnd() + Ellipsis;
        }

        return line.Length == 0 ? null : line;
    }

    /// <summary>The entries, or null when one could not be read, one came twice or there are more than were asked for.</summary>
    /// <param name="entries">The entries as read</param>
    /// <param name="asked">How many were asked for</param>
    internal static IReadOnlyList<SourceEntry>? Whole(IEnumerable<SourceEntry?> entries, int asked)
    {
        var read = entries.ToList();
        var whole = read.OfType<SourceEntry>().ToList();
        return whole.Count == read.Count && whole.Count <= asked && whole.DistinctBy(entry => entry.ExternalId).Count() == whole.Count ? whole : null;
    }
}
