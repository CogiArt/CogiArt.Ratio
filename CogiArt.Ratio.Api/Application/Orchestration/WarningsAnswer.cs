// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using System.Text.Json.Nodes;
using CogiArt.Common.Api.Mcp.Tools;
using CogiArt.Common.Api.McpClient.Run;
using CogiArt.Ratio.Api.Domain.Constants;

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// Reads the result of <see cref="VisusConnection.GetWarnings"/> strictly, for the owner alone. Only an uncut Ok answer with exactly one
/// text block that holds Visus's own frame says anything; every field of every warning has to be there in its kind. A language with an
/// empty event is left out; a warning needs one language. Anything else is "failed": never a partial list, and "none" only for a ready answer with a readable time of check and an empty list.
/// </summary>
public static class WarningsAnswer
{
    private static readonly WarningsEnd Failed = new(CallLineKind.WarningsFailed, null);

    /// <param name="result">The library's result of the call, or null when none came</param>
    public static WarningsEnd Read(McpClientCallResult? result)
    {
        if (result is not { Outcome: McpClientCallOutcome.Ok, Content: { } frame })
        {
            return Failed;
        }

        return DictorJobStatus.Safely(() => Parse(frame)) ?? Failed;
    }

    private static WarningsEnd? Parse(JsonObject frame)
    {
        if (Kind(frame[McpClientResultFrame.TruncatedKey]) != JsonValueKind.False
            || Kind(frame[McpClientResultFrame.IsErrorKey]) != JsonValueKind.False
            || frame[McpUntrustedFrame.DataKey] is not JsonArray { Count: 1 } blocks
            || Text(blocks[0]) is not { } block
            || JsonNode.Parse(block) is not JsonObject answer
            || answer[McpUntrustedFrame.DataKey] is not JsonObject data)
        {
            return null;
        }

        return Text(data[VisusConnection.StatusKey]) switch
        {
            VisusConnection.StatusReady => Ready(data),
            WarningsProtocol.StatusLoading => new WarningsEnd(CallLineKind.WarningsLoading, null),
            WarningsProtocol.StatusNoPlace or WarningsProtocol.StatusUnknownPlace => new WarningsEnd(CallLineKind.WarningsNoPlace, null),
            _ => null,
        };
    }

    private static WarningsEnd? Ready(JsonObject data)
    {
        if (Text(data[WarningsProtocol.SourceKey]) != WarningsProtocol.Source
            || Moment(data[WarningsProtocol.CheckedKey]) is not { } checkedUtc
            || Text(data[WarningsProtocol.TimeZoneKey]) is not { } zone
            || !TimeZoneInfo.TryFindSystemTimeZoneById(zone, out var found) || !found.HasIanaId
            || data[WarningsProtocol.WarningsKey] is not JsonArray items)
        {
            return null;
        }

        var warnings = items.Select(Warning).OfType<OfficialWarning>().ToList();
        return warnings.Count != items.Count
            ? null
            : new WarningsEnd(
                warnings.Count == 0 ? CallLineKind.WarningsNone : CallLineKind.WarningsFound,
                new OfficialWarnings(checkedUtc, zone, warnings));
    }

    private static OfficialWarning? Warning(JsonNode? item)
    {
        if (item is not JsonObject warning
            || Moment(warning[WarningsProtocol.SentKey]) is not { } sent
            || Moment(warning[WarningsProtocol.OnsetKey]) is not { } onset
            || Moment(warning[WarningsProtocol.ExpiresKey]) is not { } expires
            || Kind(warning[WarningsProtocol.PossibleKey]) is not (JsonValueKind.True or JsonValueKind.False)
            || !TryNumber(warning, WarningsProtocol.LevelKey, out var level) || level is { } given && given != Math.Truncate(given)
            || !TryText(warning, WarningsProtocol.ColourKey, out var colour)
            || !TryText(warning, WarningsProtocol.RegionKey, out var region)
            || !TryNumber(warning, WarningsProtocol.AltitudeKey, out var altitude)
            || !TryNumber(warning, WarningsProtocol.CeilingKey, out var ceiling)
            || Texts(warning[WarningsProtocol.TextsKey]) is not { } texts)
        {
            return null;
        }

        return new OfficialWarning(
            sent, onset, expires, warning[WarningsProtocol.PossibleKey]!.GetValue<bool>(), (int?)level, colour, region, altitude, ceiling,
            texts);
    }

    private static Dictionary<string, OfficialWarningText>? Texts(JsonNode? node)
    {
        if (node is not JsonObject { Count: > 0 } languages)
        {
            return null;
        }

        var texts = new Dictionary<string, OfficialWarningText>(StringComparer.Ordinal);
        foreach (var (language, value) in languages)
        {
            if (value is not JsonObject words
                || Text(words[WarningsProtocol.EventKey]) is not { } name
                || Text(words[WarningsProtocol.DescriptionKey]) is not { } description)
            {
                return null;
            }

            if (!string.IsNullOrWhiteSpace(name))
            {
                texts[language] = new OfficialWarningText(name, description);
            }
        }

        return texts.Count == 0 ? null : texts;
    }

    private static DateTimeOffset? Moment(JsonNode? node) =>
        node is JsonValue value && value.TryGetValue<DateTime>(out var time) && time.Kind != DateTimeKind.Unspecified
        && value.TryGetValue<DateTimeOffset>(out var moment)
            ? moment
            : null;

    private static bool TryText(JsonObject values, string name, out string? text)
    {
        var present = values.TryGetPropertyValue(name, out var node);
        text = Text(node);
        return present && (node is null || text is not null);
    }

    private static bool TryNumber(JsonObject values, string name, out double? number)
    {
        var present = values.TryGetPropertyValue(name, out var node);
        number = Kind(node) == JsonValueKind.Number ? node!.GetValue<double>() : null;
        return present && (node is null || number is not null);
    }

    private static JsonValueKind Kind(JsonNode? node) => node?.GetValueKind() ?? JsonValueKind.Null;

    private static string? Text(JsonNode? node) => Kind(node) == JsonValueKind.String ? node!.GetValue<string>() : null;
}
