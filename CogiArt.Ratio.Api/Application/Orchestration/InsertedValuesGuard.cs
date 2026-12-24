// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using CogiArt.Common.Api.McpClient.Run;

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// Hard rule 3: a Dictor draft whose placeholders the owner filled with real values (<c>insertedValues: true</c>) never reaches a
/// model. The guard walks the library's untrusted frame of a tool result: every object key <see cref="InsertedValuesKey"/> (any letter
/// case) with the value true or "true" counts, and every string that looks like JSON is parsed and walked the same way (Dictor's own
/// frame arrives as a JSON string inside the data), up to <see cref="MaxNestedParses"/> levels. A string that cannot be parsed is
/// scanned with a tolerant pattern instead (also a JSON text with a duplicate key, which <c>JsonNode</c> only refuses on enumeration). A
/// result that holds a Dictor draft or order (<see cref="DraftMarkerKey"/>, <see cref="OrderMarkerKey"/>) but was cut (the frame's
/// <c>truncated</c> flag, or such a text that no longer parses) is <see cref="DraftValueCheck.Uncheckable"/>: Dictor writes the mark
/// after the draft body, and an order puts up to ten messages before its draft, so a cut can remove the draft's id and mark together.
/// </summary>
public static partial class InsertedValuesGuard
{
    public const string InsertedValuesKey = "insertedValues";
    public const string DraftMarkerKey = "draftId";
    public const string OrderMarkerKey = "orderId";
    public const int MaxNestedParses = 4;

    private const string TrueText = "true";
    private const char ObjectStart = '{';
    private const char ArrayStart = '[';

    /// <param name="frame">The library's untrusted frame of one tool result</param>
    public static DraftValueCheck Check(JsonObject frame)
    {
        var walk = new Walk();
        Visit(frame, walk, 0);
        if (walk.Inserted)
        {
            return DraftValueCheck.InsertedValues;
        }

        var cut = frame[McpClientResultFrame.TruncatedKey] is JsonValue truncated
            && truncated.GetValueKind() == JsonValueKind.True;
        return walk.DraftSeen && (cut || walk.DraftTextUnparsed) ? DraftValueCheck.Uncheckable : DraftValueCheck.Clear;
    }

    /// <summary>As <see cref="Check"/>, but content that cannot be walked is <see cref="DraftValueCheck.Uncheckable"/> (fail closed).</summary>
    /// <param name="value">The frame of a result, or one entry of a list in it</param>
    public static DraftValueCheck SafeCheck(JsonObject value)
    {
        try
        {
            return Check(value);
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException or JsonException)
        {
            return DraftValueCheck.Uncheckable;
        }
    }

    private static void Visit(JsonNode? node, Walk walk, int depth)
    {
        switch (node)
        {
            case JsonObject value:
                foreach (var (key, child) in value)
                {
                    if (string.Equals(key, InsertedValuesKey, StringComparison.OrdinalIgnoreCase) && IsTrue(child))
                    {
                        walk.Inserted = true;
                    }

                    if (IsMarker(key))
                    {
                        walk.DraftSeen = true;
                    }

                    Visit(child, walk, depth);
                }

                break;
            case JsonArray items:
                foreach (var item in items)
                {
                    Visit(item, walk, depth);
                }

                break;
            case JsonValue leaf when leaf.GetValueKind() == JsonValueKind.String:
                VisitText(leaf.GetValue<string>(), walk, depth);
                break;
        }
    }

    private static void VisitText(string text, Walk walk, int depth)
    {
        var trimmed = text.TrimStart();
        if (depth < MaxNestedParses && trimmed.Length > 0 && (trimmed[0] == ObjectStart || trimmed[0] == ArrayStart))
        {
            try
            {
                Visit(JsonNode.Parse(trimmed), walk, depth + 1);
                return;
            }
            catch (Exception exception) when (exception is JsonException or ArgumentException or InvalidOperationException)
            {
            }
        }

        if (InsertedTruePattern().IsMatch(text))
        {
            walk.Inserted = true;
        }

        if (text.Contains(DraftMarkerKey, StringComparison.OrdinalIgnoreCase) || text.Contains(OrderMarkerKey, StringComparison.OrdinalIgnoreCase))
        {
            walk.DraftSeen = true;
            walk.DraftTextUnparsed = true;
        }
    }

    private static bool IsMarker(string key) =>
        string.Equals(key, DraftMarkerKey, StringComparison.OrdinalIgnoreCase) || string.Equals(key, OrderMarkerKey, StringComparison.OrdinalIgnoreCase);

    private static bool IsTrue(JsonNode? node) => node is JsonValue value && value.GetValueKind() switch
    {
        JsonValueKind.True => true,
        JsonValueKind.String => string.Equals(value.GetValue<string>().Trim(), TrueText, StringComparison.OrdinalIgnoreCase),
        _ => false,
    };

    [GeneratedRegex(@"insertedValues(?:\\u0022|\\|\W){0,12}true", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex InsertedTruePattern();

    private sealed class Walk
    {
        public bool Inserted { get; set; }

        public bool DraftSeen { get; set; }

        public bool DraftTextUnparsed { get; set; }
    }
}
