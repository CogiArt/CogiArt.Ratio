// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using System.Text.Json.Nodes;
using CogiArt.Common.Api.Mcp.Tools;
using CogiArt.Common.Api.McpClient.Run;
using CogiArt.Ratio.Api.Domain.Constants;

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// Reads from the result of the search of Visus only how it ended and, for results, each title and http or https address, the same pair once. An answer
/// that cannot be read says nothing here; the call then gets its ordinary line.
/// </summary>
public static class SearchAnswer
{
    private static readonly Dictionary<string, CallLineKind> Statuses = new(StringComparer.Ordinal)
    {
        ["results"] = CallLineKind.SearchFound,
        ["empty"] = CallLineKind.SearchEmpty,
        ["dailyLimit"] = CallLineKind.SearchDailyLimit,
        ["noKey"] = CallLineKind.SearchNoKey,
        ["keyRefused"] = CallLineKind.SearchKeyRefused,
        ["serviceLimit"] = CallLineKind.SearchServiceLimit,
        ["unavailable"] = CallLineKind.SearchUnavailable,
    };

    private static readonly string[] InvalidCodes = ["invalidInput", "invalidQuery"];

    /// <param name="result">The library's result of the call</param>
    public static SearchEnd? Read(McpClientCallResult result) =>
        result.Outcome is McpClientCallOutcome.Ok or McpClientCallOutcome.ToolError && result.Content?[McpUntrustedFrame.DataKey] is JsonArray items
            ? items.Select(item => ReadItem(item, result.Outcome)).FirstOrDefault(end => end is not null)
            : null;

    private static SearchEnd? ReadItem(JsonNode? item, McpClientCallOutcome outcome)
    {
        SearchEnd? end = null;
        DictorJobStatus.Safely(() =>
        {
            end = Parse(item, outcome);
            return string.Empty;
        });
        return end;
    }

    private static SearchEnd? Parse(JsonNode? item, McpClientCallOutcome outcome)
    {
        if (item is not JsonValue text || text.GetValueKind() != JsonValueKind.String
            || JsonNode.Parse(text.GetValue<string>()) is not JsonObject answer)
        {
            return null;
        }

        if (outcome == McpClientCallOutcome.ToolError)
        {
            return Text(answer, SearchProtocol.CodeKey) is { } code && InvalidCodes.Contains(code, StringComparer.Ordinal)
                ? new SearchEnd(CallLineKind.SearchInvalid, null)
                : null;
        }

        if (answer[McpUntrustedFrame.DataKey] is not JsonObject data || Text(data, VisusConnection.StatusKey) is not { } status
            || !Statuses.TryGetValue(status, out var line))
        {
            return null;
        }

        return new SearchEnd(line, line == CallLineKind.SearchFound ? Sources(data) : null);
    }

    private static List<SearchSource> Sources(JsonObject data) =>
        (data[SearchProtocol.ResultsKey] as JsonArray ?? [])
            .OfType<JsonObject>()
            .Select(Source)
            .OfType<SearchSource>()
            .Distinct()
            .Take(SearchProtocol.MaxSources)
            .ToList();

    private static SearchSource? Source(JsonObject hit)
    {
        if (Text(hit, SearchProtocol.AddressKey) is not { } address || !Uri.TryCreate(address, UriKind.Absolute, out var link)
            || link.Scheme != Uri.UriSchemeHttp && link.Scheme != Uri.UriSchemeHttps)
        {
            return null;
        }

        var title = InvisibleText.Reveal(string.Join(' ', (Text(hit, SearchProtocol.TitleKey) ?? string.Empty)
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)));
        if (title.Length > SearchProtocol.MaxTitleChars)
        {
            var end = SearchProtocol.MaxTitleChars;
            title = title[..(char.IsHighSurrogate(title[end - 1]) ? end - 1 : end)];
        }

        return new SearchSource(title.Length == 0 ? link.IdnHost : title, link.AbsoluteUri, link.IdnHost);
    }

    private static string? Text(JsonObject values, string name) =>
        values[name] is JsonValue value && value.GetValueKind() == JsonValueKind.String ? value.GetValue<string>() : null;
}
