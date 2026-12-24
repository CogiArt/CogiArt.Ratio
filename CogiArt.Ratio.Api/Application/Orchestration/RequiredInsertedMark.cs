// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using System.Text.Json.Nodes;
using CogiArt.Common.Api.Mcp.Tools;
using CogiArt.Common.Api.McpClient.Run;
using CogiArt.Ratio.Api.Domain.Constants;

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// Hard rule 3 for the two Dictor tools that read drafts (<see cref="DictorListProtocol.ReadTools"/>): the <c>insertedValues</c> mark must
/// be there as a boolean, a result that does not say it is withheld. Every order, every draft in it and every other object with an order
/// or draft id needs its own mark, and no key of that name, in any letter case, may hold anything but a boolean. An order without a
/// draft and an empty list need none beyond that. An answer that cannot be read as Dictor's frame has no mark. An error answer carries
/// no draft, so it needs no mark unless it holds such an object after all. Text inside the answer that happens to be JSON is not read
/// here; the mark "true" in it is found by <see cref="InsertedValuesGuard"/>, which runs before.
/// </summary>
public static class RequiredInsertedMark
{
    private static readonly string[] IdKeys = [DictorJobProtocol.OrderIdKey, InsertedValuesGuard.DraftMarkerKey];
    private static readonly string[] DraftKeys = [DictorJobProtocol.DraftKey, DictorListProtocol.LatestDraftKey];
    private static readonly string[] MarkKeys = [DictorListProtocol.InsertedValuesKey];
    private static readonly JsonDocumentOptions Strict = new() { AllowDuplicateProperties = false };

    /// <param name="frame">The library's untrusted frame of one result of a Dictor connection</param>
    /// <returns>True when the result is one of the two tools' and a mark is missing or no boolean</returns>
    public static bool IsMissing(JsonObject frame)
    {
        try
        {
            return ToolOf(frame) is { } tool
                && DictorListProtocol.ReadTools.Contains(tool, StringComparer.Ordinal)
                && !(Is(frame[McpClientResultFrame.IsErrorKey], JsonValueKind.True) ? ErrorHolds(frame) : AnswerHolds(frame));
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException or JsonException)
        {
            return true;
        }
    }

    private static bool AnswerHolds(JsonObject frame) =>
        frame[McpUntrustedFrame.DataKey] is JsonArray { Count: 1 } blocks
        && Text(blocks[0]) is { } text
        && JsonNode.Parse(text, documentOptions: Strict) is JsonObject answer
        && answer[McpUntrustedFrame.DataKey] switch
        {
            JsonArray orders => ToolOf(frame) == DictorListProtocol.ListDrafts && orders.All(HasMark),
            JsonObject order => ToolOf(frame) == DictorListProtocol.GetDraft && HasMark(order),
            _ => false,
        }
        && MarksHold(answer);

    private static bool ErrorHolds(JsonObject frame) =>
        frame[McpUntrustedFrame.DataKey] is JsonArray blocks
        && blocks.All(block => Text(block) is { } text ? ErrorTextHolds(text) : MarksHold(block));

    private static bool ErrorTextHolds(string text)
    {
        JsonNode? answer;
        try
        {
            answer = JsonNode.Parse(text, documentOptions: Strict);
        }
        catch (JsonException)
        {
            return !text.Contains(DictorListProtocol.InsertedValuesKey, StringComparison.OrdinalIgnoreCase);
        }

        return MarksHold(answer);
    }

    private static bool MarksHold(JsonNode? node) => node switch
    {
        JsonObject value => (HasMark(value) || !value.Any(pair => IsOneOf(pair.Key, IdKeys)))
            && value.All(pair => (!IsOneOf(pair.Key, MarkKeys) || IsBoolean(pair.Value))
                && (!IsOneOf(pair.Key, DraftKeys) || pair.Value is null || HasMark(pair.Value))
                && MarksHold(pair.Value)),
        JsonArray items => items.All(MarksHold),
        _ => true,
    };

    private static bool HasMark(JsonNode? node) => node is JsonObject value && IsBoolean(value[DictorListProtocol.InsertedValuesKey]);

    private static bool IsOneOf(string key, string[] keys) => keys.Contains(key, StringComparer.OrdinalIgnoreCase);

    private static bool IsBoolean(JsonNode? node) => Is(node, JsonValueKind.True) || Is(node, JsonValueKind.False);

    private static string? ToolOf(JsonObject frame) => Text((frame[McpClientResultFrame.SourceKey] as JsonObject)?[McpClientResultFrame.ToolKey]);

    private static bool Is(JsonNode? node, JsonValueKind kind) => node is JsonValue value && value.GetValueKind() == kind;

    private static string? Text(JsonNode? node) => Is(node, JsonValueKind.String) ? node!.GetValue<string>() : null;
}
