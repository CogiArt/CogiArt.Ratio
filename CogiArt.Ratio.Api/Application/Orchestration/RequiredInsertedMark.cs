// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using System.Text.Json.Nodes;
using CogiArt.Common.Api.Mcp.Tools;
using CogiArt.Common.Api.McpClient.Run;
using CogiArt.Ratio.Api.Domain.Constants;

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// Hard rule 3 for Dictor's tools: the <c>insertedValues</c> mark must be there as a boolean, a result that does not say it is withheld.
/// In an answer of the two reading tools (<see cref="DictorListProtocol.ReadTools"/>) every order, every draft in it and every other
/// object with an order or draft id needs its own mark, and no key of that name, in any letter case, may hold anything but a boolean. An
/// order without a draft and an empty list need none beyond that. Anything that cannot be read as Dictor's whole frame is withheld, and
/// an error answer passes only as Dictor's refusal: one object with nothing but a short code. In an answer of the job tools
/// (<see cref="DictorJobProtocol.JobTools"/>) only a draft needs the mark, wherever in the answer it stands, and one that is no object
/// has none; a running job, a question back (draft null), a refusal and a text that is no JSON pass.
/// Text inside an answer that happens to be JSON is not read here; the mark "true" in it is found by <see cref="InsertedValuesGuard"/>,
/// which runs before.
/// </summary>
public static class RequiredInsertedMark
{
    private const int MaxCodeChars = 40;
    private const char CodeSeparator = '_';

    private static readonly string[] IdKeys = [DictorJobProtocol.OrderIdKey, InsertedValuesGuard.DraftMarkerKey];
    private static readonly string[] DraftKeys = [DictorJobProtocol.DraftKey, DictorListProtocol.LatestDraftKey];
    private static readonly string[] MarkKeys = [DictorListProtocol.InsertedValuesKey];
    private static readonly JsonDocumentOptions Strict = new() { AllowDuplicateProperties = false };

    /// <param name="frame">The library's untrusted frame of one result of a Dictor connection</param>
    /// <returns>True when the tool's answers need the mark and it is missing or no boolean</returns>
    public static bool IsMissing(JsonObject frame)
    {
        try
        {
            if (IsJobAnswer(frame))
            {
                return frame[McpUntrustedFrame.DataKey] is JsonArray blocks
                    && blocks.Any(block => HasUnmarkedDraft(Text(block) is { } text ? Parsed(text) : block));
            }

            return IsOneOf(ToolOf(frame), DictorListProtocol.ReadTools)
                && !(Is(frame[McpClientResultFrame.TruncatedKey], JsonValueKind.False)
                    && (Is(frame[McpClientResultFrame.IsErrorKey], JsonValueKind.True) ? IsRefusal(frame) : AnswerHolds(frame)));
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException or JsonException)
        {
            return true;
        }
    }

    /// <summary>True when the result is an answer of one of Dictor's job tools.</summary>
    /// <param name="frame">The library's untrusted frame of one result of a Dictor connection</param>
    public static bool IsJobAnswer(JsonObject frame) => IsOneOf(ToolOf(frame), DictorJobProtocol.JobTools);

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

    private static bool IsRefusal(JsonObject frame) =>
        frame[McpUntrustedFrame.DataKey] is JsonArray { Count: 1 } blocks
        && Text(blocks[0]) is { } text
        && JsonNode.Parse(text, documentOptions: Strict) is JsonObject { Count: 1 } refusal
        && Text(refusal[DictorJobProtocol.CodeKey]) is { Length: > 0 and <= MaxCodeChars } code
        && code.All(letter => char.IsAsciiLetter(letter) || letter == CodeSeparator);

    private static bool HasUnmarkedDraft(JsonNode? node) => node switch
    {
        JsonObject value => value.Any(pair => IsUnmarkedDraft(pair.Key, pair.Value) || HasUnmarkedDraft(pair.Value)),
        JsonArray items => items.Any(HasUnmarkedDraft),
        _ => false,
    };

    private static bool IsUnmarkedDraft(string key, JsonNode? value) => IsOneOf(key, DraftKeys) && value is not null && !HasMark(value);

    /// <summary>The JSON of a block, or null for a text that is none (it then holds no draft object).</summary>
    private static JsonNode? Parsed(string text)
    {
        try
        {
            return JsonNode.Parse(text);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static bool MarksHold(JsonNode? node) => node switch
    {
        JsonObject value => (HasMark(value) || !value.Any(pair => IsOneOf(pair.Key, IdKeys)))
            && value.All(pair => (!IsOneOf(pair.Key, MarkKeys) || IsBoolean(pair.Value))
                && !IsUnmarkedDraft(pair.Key, pair.Value)
                && MarksHold(pair.Value)),
        JsonArray items => items.All(MarksHold),
        _ => true,
    };

    private static bool HasMark(JsonNode? node) => node is JsonObject value && IsBoolean(value[DictorListProtocol.InsertedValuesKey]);

    private static bool IsOneOf(string? key, string[] keys) => key is not null && keys.Contains(key, StringComparer.OrdinalIgnoreCase);

    private static bool IsBoolean(JsonNode? node) => Is(node, JsonValueKind.True) || Is(node, JsonValueKind.False);

    private static string? ToolOf(JsonObject frame) => Text((frame[McpClientResultFrame.SourceKey] as JsonObject)?[McpClientResultFrame.ToolKey]);

    private static bool Is(JsonNode? node, JsonValueKind kind) => node is JsonValue value && value.GetValueKind() == kind;

    private static string? Text(JsonNode? node) => Is(node, JsonValueKind.String) ? node!.GetValue<string>() : null;
}
