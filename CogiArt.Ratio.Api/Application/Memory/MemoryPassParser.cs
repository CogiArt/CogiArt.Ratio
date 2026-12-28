// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Api.Domain.Memory;

namespace CogiArt.Ratio.Api.Application.Memory;

/// <summary>
/// Parses the pass output strictly: the root holds only <c>entries</c>; each entry only <c>kind</c>, <c>text</c>, <c>quote</c>,
/// <c>command</c> (required) and <c>replacesItemId</c>, <c>pastedMarker</c>, <c>keywords</c> (optional, may be null; keywords an array of strings, kept only for a project or decision, never counted or measured here: the pass cleans them); at most
/// <see cref="MemoryLimits.PassMaxEntries"/> entries that are not facts about the owner (those, marked <c>aboutOwner</c>, are not counted; an unknown <c>aboutField</c> is none); a preference or rule without a pasted marker needs a text. Anything else (also an unknown or padded kind, numeric kind text, or a key twice in an object) gives
/// null: the whole output is discarded, never a part. One surrounding code fence is removed first.
/// </summary>
public static class MemoryPassParser
{
    private const string Fence = "```";
    private const char LineBreak = '\n';
    private const string EntriesKey = "entries";
    private const string KindKey = "kind";
    private const string TextKey = "text";
    private const string QuoteKey = "quote";
    private const string ReplacesKey = "replacesItemId";
    private const string CommandKey = "command";
    private const string MarkerKey = "pastedMarker";
    private const string KeywordsKey = "keywords";
    private const string AboutOwnerKey = "aboutOwner";
    private const string AboutFieldKey = "aboutField";
    private static readonly string[] KindNames = Enum.GetNames<MemoryPassKind>();
    private static readonly HashSet<string> EntryKeys = [KindKey, TextKey, QuoteKey, ReplacesKey, CommandKey, MarkerKey, KeywordsKey, AboutOwnerKey, AboutFieldKey];

    /// <param name="content">The model's answer</param>
    public static IReadOnlyList<MemoryPassEntry>? Parse(string? content)
    {
        if (string.IsNullOrWhiteSpace(content))
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(Unfenced(content.Trim()));
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object || root.EnumerateObject().Count() != 1
                || !root.TryGetProperty(EntriesKey, out var entries) || entries.ValueKind != JsonValueKind.Array)
            {
                return null;
            }

            var parsed = new List<MemoryPassEntry>();
            foreach (var element in entries.EnumerateArray())
            {
                if (Entry(element) is not { } entry)
                {
                    return null;
                }

                parsed.Add(entry);
            }

            return parsed.Count(entry => !entry.AboutOwner) > MemoryLimits.PassMaxEntries ? null : parsed;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static MemoryPassEntry? Entry(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Object || element.EnumerateObject().Any(property => !EntryKeys.Contains(property.Name)) || HasDuplicateName(element)
            || !element.TryGetProperty(KindKey, out var kindValue) || kindValue.ValueKind != JsonValueKind.String
            || !TryKind(kindValue.GetString(), out var kind)
            || !element.TryGetProperty(TextKey, out var textValue) || textValue.ValueKind != JsonValueKind.String
            || !element.TryGetProperty(QuoteKey, out var quoteValue) || quoteValue.ValueKind != JsonValueKind.String
            || !element.TryGetProperty(CommandKey, out var commandValue) || commandValue.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
        {
            return null;
        }

        var text = textValue.GetString()!.Trim();
        var quote = quoteValue.GetString()!.Trim();
        if (text.Length > MemoryLimits.ItemMaxChars || quote.Length == 0 || quote.Length > MemoryLimits.QuoteMaxChars
            || !TryReplaces(element, out var replaces) || !TryMarker(element, out var marker) || !TryKeywords(element, out var keywords)
            || !TryFlag(element, AboutOwnerKey, out var aboutOwner)
            || ((aboutOwner || kind != MemoryPassKind.OneOff) && marker is null && text.Length == 0))
        {
            return null;
        }

        var anchored = kind is MemoryPassKind.Project or MemoryPassKind.Decision;
        var fact = aboutOwner && marker is null;
        return new MemoryPassEntry(kind, text, quote, replaces, commandValue.GetBoolean(), marker, anchored ? keywords : [], fact, fact ? Field(element) : null);
    }

    private static bool TryFlag(JsonElement element, string key, out bool flag)
    {
        flag = false;
        if (!element.TryGetProperty(key, out var value) || value.ValueKind == JsonValueKind.Null)
        {
            return true;
        }

        flag = value.ValueKind == JsonValueKind.True;
        return value.ValueKind is JsonValueKind.True or JsonValueKind.False;
    }

    private static AboutOwnerField? Field(JsonElement element) =>
        element.TryGetProperty(AboutFieldKey, out var value) && value.ValueKind == JsonValueKind.String
            && Enum.GetNames<AboutOwnerField>().Contains(value.GetString(), StringComparer.Ordinal)
            ? Enum.Parse<AboutOwnerField>(value.GetString()!)
            : null;

    private static bool TryKind(string? name, out MemoryPassKind kind)
    {
        kind = default;
        return name is not null && Array.Exists(KindNames, known => string.Equals(known, name, StringComparison.Ordinal))
            && Enum.TryParse(name, ignoreCase: false, out kind);
    }

    private static bool HasDuplicateName(JsonElement element)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        return element.EnumerateObject().Any(property => !names.Add(property.Name));
    }

    private static bool TryReplaces(JsonElement element, out Guid? replaces)
    {
        replaces = null;
        if (!element.TryGetProperty(ReplacesKey, out var value) || value.ValueKind == JsonValueKind.Null)
        {
            return true;
        }

        if (value.ValueKind == JsonValueKind.String && Guid.TryParse(value.GetString(), out var id))
        {
            replaces = id;
            return true;
        }

        return false;
    }

    private static bool TryMarker(JsonElement element, out int? marker)
    {
        marker = null;
        if (!element.TryGetProperty(MarkerKey, out var value) || value.ValueKind == JsonValueKind.Null)
        {
            return true;
        }

        if (value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var number) && number > 0)
        {
            marker = number;
            return true;
        }

        return false;
    }

    private static bool TryKeywords(JsonElement element, out IReadOnlyList<string> keywords)
    {
        keywords = [];
        if (!element.TryGetProperty(KeywordsKey, out var value) || value.ValueKind == JsonValueKind.Null)
        {
            return true;
        }

        if (value.ValueKind != JsonValueKind.Array || value.EnumerateArray().Any(item => item.ValueKind != JsonValueKind.String))
        {
            return false;
        }

        keywords = value.EnumerateArray().Select(item => item.GetString()!.Trim()).ToList();
        return true;
    }

    private static string Unfenced(string content)
    {
        if (!content.StartsWith(Fence, StringComparison.Ordinal) || !content.EndsWith(Fence, StringComparison.Ordinal) || content.Length < 2 * Fence.Length)
        {
            return content;
        }

        var firstLineEnd = content.IndexOf(LineBreak);
        return firstLineEnd < 0 ? content : content[(firstLineEnd + 1)..^Fence.Length];
    }
}
