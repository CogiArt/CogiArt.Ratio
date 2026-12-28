// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using System.Text.Json.Nodes;
using CogiArt.Common.Api.Mcp.Tools;
using CogiArt.Common.Api.McpClient.Run;
using CogiArt.Ratio.Api.Domain.Constants;

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// The one exception of hard rule 3 to "withhold the whole result": in Dictor's order list only the entries that hold, or may hold,
/// owner-inserted values are withheld. A withheld entry is built anew from a positive list: the order id (a canonical lower-case GUID),
/// the order's creation time as parsed and written anew by Ratio, and Ratio's fixed mark and notice; nothing else of the source.
/// Fail closed: the split happens only when the library's frame and Dictor's frame inside it have exactly the expected keys, the result
/// is neither cut nor an error, no key is doubled, every entry and its latest draft have exactly the keys Dictor writes with plain values
/// and explicit boolean marks, no order id occurs twice, nothing outside the entries is suspicious to
/// <see cref="InsertedValuesGuard"/>, and the rebuilt frame passes that guard. Otherwise there is no split and the caller withholds
/// everything. The reason is neither returned nor logged, so no part of an answer can leave through a message.
/// </summary>
public static class DraftListSplit
{
    public const string WithheldKey = "withheld";

    private static readonly string[] FrameKeys =
    [
        McpUntrustedFrame.FlagKey, McpUntrustedFrame.NoticeKey, McpClientResultFrame.SourceKey, McpClientResultFrame.IsErrorKey,
        McpClientResultFrame.TruncatedKey, McpUntrustedFrame.DataKey,
    ];

    private static readonly string[] SourceKeys = [McpClientResultFrame.ConnectionKey, McpClientResultFrame.ToolKey];
    private static readonly string[] AnswerKeys = [McpUntrustedFrame.FlagKey, McpUntrustedFrame.NoticeKey, McpUntrustedFrame.DataKey];
    private static readonly JsonDocumentOptions Strict = new() { AllowDuplicateProperties = false };

    /// <param name="frame">The library's untrusted frame of one result; it is not changed</param>
    /// <returns>The frame for the model and how many entries are withheld in it, or null when everything has to be withheld</returns>
    public static (JsonObject Frame, int Withheld)? Of(JsonObject frame)
    {
        try
        {
            return Split(frame);
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException or JsonException or FormatException)
        {
            return null;
        }
    }

    private static (JsonObject Frame, int Withheld)? Split(JsonObject frame)
    {
        if (!HasExactly(frame, FrameKeys)
            || !Is(frame[McpUntrustedFrame.FlagKey], JsonValueKind.True)
            || !Is(frame[McpUntrustedFrame.NoticeKey], JsonValueKind.String)
            || !Is(frame[McpClientResultFrame.IsErrorKey], JsonValueKind.False)
            || !Is(frame[McpClientResultFrame.TruncatedKey], JsonValueKind.False)
            || frame[McpClientResultFrame.SourceKey] is not JsonObject source
            || !HasExactly(source, SourceKeys)
            || !Is(source[McpClientResultFrame.ConnectionKey], JsonValueKind.String)
            || Text(source[McpClientResultFrame.ToolKey]) != DictorListProtocol.ListDrafts
            || frame[McpUntrustedFrame.DataKey] is not JsonArray { Count: 1 } blocks
            || Text(blocks[0]) is not { } text
            || JsonNode.Parse(text, documentOptions: Strict) is not JsonObject answer
            || !HasExactly(answer, AnswerKeys)
            || !Is(answer[McpUntrustedFrame.FlagKey], JsonValueKind.True)
            || Text(answer[McpUntrustedFrame.NoticeKey]) is not { } notice
            || answer[McpUntrustedFrame.DataKey] is not JsonArray entries
            || !entries.All(IsExpected)
            || !AreDistinct(entries)
            || !IsClear(With(frame, notice)))
        {
            return null;
        }

        var marked = entries.Select(entry => IsMarked((JsonObject)entry!)).ToList();
        var withheld = marked.Count(isMarked => isMarked);
        if (withheld == 0)
        {
            return null;
        }

        var shown = new JsonArray(entries.Select((entry, index) => marked[index] ? Withheld((JsonObject)entry!) : entry!.DeepClone()).ToArray());
        var rebuilt = With(frame, McpUntrustedFrame.Wrap(shown).ToJsonString());
        return IsClear(rebuilt) ? (rebuilt, withheld) : null;
    }

    private static JsonObject With(JsonObject frame, string text)
    {
        var copy = (JsonObject)frame.DeepClone();
        copy[McpUntrustedFrame.DataKey] = new JsonArray(JsonValue.Create(text));
        return copy;
    }

    private static JsonNode Withheld(JsonObject entry)
    {
        var shown = new JsonObject
        {
            [DictorJobProtocol.OrderIdKey] = OrderId(entry),
            [WithheldKey] = true,
            [McpUntrustedFrame.NoticeKey] = OrchestrationTexts.ListEntryWithheld,
        };
        if (ResultDate.Normalise(entry[DictorListProtocol.CreatedUtcKey]) is { } created)
        {
            shown[DictorListProtocol.CreatedUtcKey] = created;
        }

        return shown;
    }

    private static bool IsExpected(JsonNode? node) =>
        node is JsonObject entry
        && HasExactly(entry, DictorListProtocol.EntryKeys)
        && OrderId(entry) is not null
        && IsFlat(entry, DictorListProtocol.LatestDraftKey)
        && IsBoolean(entry[DictorListProtocol.InsertedValuesKey])
        && entry[DictorListProtocol.LatestDraftKey] switch
        {
            null => true,
            JsonObject draft => HasExactly(draft, DictorListProtocol.LatestDraftKeys)
                && IsFlat(draft)
                && IsBoolean(draft[DictorListProtocol.InsertedValuesKey]),
            _ => false,
        };

    private static bool IsMarked(JsonObject entry) =>
        !IsClear(entry)
        || !Is(entry[DictorListProtocol.InsertedValuesKey], JsonValueKind.False)
        || entry[DictorListProtocol.LatestDraftKey] is JsonObject draft && !Is(draft[DictorListProtocol.InsertedValuesKey], JsonValueKind.False);

    private static bool AreDistinct(JsonArray entries) =>
        entries.Select(entry => OrderId((JsonObject)entry!)).Distinct(StringComparer.Ordinal).Count() == entries.Count;

    private static bool IsFlat(JsonObject value, string? except = null) =>
        value.All(pair => pair.Key == except || pair.Value is null or JsonValue);

    private static bool IsBoolean(JsonNode? node) => Is(node, JsonValueKind.True) || Is(node, JsonValueKind.False);

    private static string? OrderId(JsonObject entry) => CanonicalId(entry[DictorJobProtocol.OrderIdKey]);

    /// <summary>The id a node holds when it is a GUID in canonical lower-case form, else null.</summary>
    /// <param name="node">A node of another app's answer</param>
    internal static string? CanonicalId(JsonNode? node) =>
        Text(node) is { } text
        && Guid.TryParseExact(text, DictorJobProtocol.OrderIdFormat, out var parsed)
        && string.Equals(parsed.ToString(DictorJobProtocol.OrderIdFormat), text, StringComparison.Ordinal)
            ? text
            : null;

    private static bool IsClear(JsonObject value) => InsertedValuesGuard.SafeCheck(value) == DraftValueCheck.Clear;

    private static bool HasExactly(JsonObject value, string[] keys) => value.Count == keys.Length && keys.All(value.ContainsKey);

    private static bool Is(JsonNode? node, JsonValueKind kind) => node is JsonValue value && value.GetValueKind() == kind;

    private static string? Text(JsonNode? node) => Is(node, JsonValueKind.String) ? node!.GetValue<string>() : null;
}
