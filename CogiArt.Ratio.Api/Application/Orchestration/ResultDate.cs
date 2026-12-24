// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using CogiArt.Common.Api.Mcp.Tools;
using CogiArt.Common.Api.McpClient.Run;

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// The date a tool result carries, if it carries exactly one: properties named <see cref="DateKey"/> or <see cref="ReceivedKey"/>
/// (any letter case) in the frame's data, also in a text block that is JSON, holding a day (<c>yyyy-MM-dd</c>) or an ISO instant with a
/// zone. A string inside such JSON is not parsed again. That does not make the date the server's own: a server can pass text of a
/// sender, such as a mail body, through as a whole text block, and if that text is JSON the date is the sender's. The value is parsed
/// and written anew by Ratio, so no other text of a result can leave through it. No date when there is none, when two differ or when the
/// result was cut.
/// </summary>
public static class ResultDate
{
    public const string DateKey = "date";
    public const string ReceivedKey = "receivedUtc";
    public const string DayFormat = "yyyy-MM-dd";
    private const string InstantFormat = "yyyy-MM-ddTHH:mm:ssZ";
    private const int MaxDepth = 8;

    private static readonly string[] DateKeys = [DateKey, ReceivedKey];
    private static readonly string[] InstantInputs = ["yyyy-MM-ddTHH:mm:ssK", "yyyy-MM-ddTHH:mm:ss.FFFFFFFK", "yyyy-MM-ddTHH:mmK"];

    /// <param name="frame">The library's untrusted frame of one tool result</param>
    public static string? Of(JsonObject frame)
    {
        if (frame[McpClientResultFrame.TruncatedKey]?.GetValue<bool>() == true)
        {
            return null;
        }

        var found = new HashSet<string>(StringComparer.Ordinal);
        var unreadable = false;
        try
        {
            foreach (var block in frame[McpUntrustedFrame.DataKey] as JsonArray ?? [])
            {
                Collect(Parsed(block), found, ref unreadable, 0);
            }
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException)
        {
            return null;
        }

        return !unreadable && found.Count == 1 ? found.Single() : null;
    }

    private static void Collect(JsonNode? node, HashSet<string> found, ref bool unreadable, int depth)
    {
        if (depth > MaxDepth)
        {
            unreadable = true;
            return;
        }

        switch (node)
        {
            case JsonObject value:
                foreach (var (key, child) in value)
                {
                    if (DateKeys.Contains(key, StringComparer.OrdinalIgnoreCase))
                    {
                        if (Normalise(child) is { } date)
                        {
                            found.Add(date);
                        }
                        else
                        {
                            unreadable = true;
                        }
                    }

                    Collect(child, found, ref unreadable, depth + 1);
                }

                break;
            case JsonArray items:
                foreach (var item in items)
                {
                    Collect(item, found, ref unreadable, depth + 1);
                }

                break;
        }
    }

    private static JsonNode? Parsed(JsonNode? block)
    {
        if (block is not JsonValue value || !value.TryGetValue<string>(out var text))
        {
            return block;
        }

        try
        {
            return JsonNode.Parse(text);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>The day or instant a value holds, written anew by Ratio, or null when it is neither.</summary>
    /// <param name="node">A value of a result</param>
    internal static string? Normalise(JsonNode? node)
    {
        if (node is not JsonValue value || !value.TryGetValue<string>(out var text))
        {
            return null;
        }

        if (DateOnly.TryParseExact(text, DayFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var day))
        {
            return day.ToString(DayFormat, CultureInfo.InvariantCulture);
        }

        var zoned = text.EndsWith('Z') || text.Length > DayFormat.Length && text.AsSpan(DayFormat.Length).IndexOfAny('+', '-') >= 0;
        return zoned && DateTimeOffset.TryParseExact(text, InstantInputs, CultureInfo.InvariantCulture, DateTimeStyles.None, out var instant)
            ? instant.UtcDateTime.ToString(InstantFormat, CultureInfo.InvariantCulture)
            : null;
    }
}
