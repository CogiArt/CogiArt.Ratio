// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using System.Text.Json.Nodes;
using CogiArt.Common.Api.Llm.Providers;
using CogiArt.Common.Api.Mcp.Tools;

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// Shortens carried tool results to one common length, the largest with which the whole history fits. Only the data inside a result's
/// untrusted frame changes: it becomes one string, the first characters of the data written as compact JSON; flag and source stay, and
/// Ratio's notice that text is missing stands outside the frame. A result without a frame stays. A results message that cannot be read
/// is replaced by an empty list and the notice. The measured size is that of the message as it will be sent.
/// </summary>
internal static class ToolResultShortening
{
    private const char NoticeSeparator = ' ';
    private const int Halves = 2;

    /// <param name="messages">The carried history; changed messages are replaced, no message object is changed</param>
    /// <param name="first">The index from which the results messages may be shortened</param>
    /// <param name="maxTokens">The most the whole history may need</param>
    /// <returns>True when something of a result is missing now</returns>
    public static bool Apply(List<LLMMessage> messages, int first, int maxTokens)
    {
        var entries = Enumerable.Range(first, messages.Count - first)
            .Where(index => HistoryTrim.IsToolResults(messages[index]))
            .Select(index => (Index: index, Results: Read(messages[index].Content)))
            .ToList();
        var fixedChars = HistoryTrim.Length(messages) - entries.Sum(entry => (long)messages[entry.Index].Content.Length);
        bool Fits(int length) =>
            (fixedChars + entries.Sum(entry => (long)Write(entry.Results, length).Length)) / HistoryTrim.CharsPerToken <= maxTokens;

        var common = LargestFitting(
            entries.SelectMany(entry => entry.Results ?? []).Select(result => Source(result)?.Length).OfType<int>(), Fits);
        var changed = false;
        foreach (var (index, results) in entries)
        {
            var content = Write(results, common);
            if (results is not null && !results.Any(result => Source(result)?.Length > common))
            {
                continue;
            }

            changed |= content != messages[index].Content;
            messages[index] = new LLMMessage { Role = messages[index].Role, Content = content };
        }

        return changed;
    }

    /// <summary>
    /// Between two neighbouring data lengths the same results are shortened and the size only grows with the common length, so the
    /// ranges are tried from the longest down and the first one whose lower end fits is bisected.
    /// </summary>
    private static int LargestFitting(IEnumerable<int> lengths, Func<int, bool> fits)
    {
        var bounds = lengths.Append(0).Distinct().Order().ToList();
        if (fits(bounds[^1]))
        {
            return bounds[^1];
        }

        for (var range = bounds.Count - 1; range > 0; range--)
        {
            var low = bounds[range - 1];
            if (!fits(low))
            {
                continue;
            }

            var high = bounds[range] - 1;
            while (low < high)
            {
                var middle = high - (high - low) / Halves;
                if (fits(middle))
                {
                    low = middle;
                }
                else
                {
                    high = middle - 1;
                }
            }

            return low;
        }

        return 0;
    }

    private static List<JsonObject>? Read(string content)
    {
        try
        {
            return JsonNode.Parse(content[OrchestrationTexts.ToolResultsHeader.Length..]) is JsonArray items && items.All(item => item is JsonObject)
                ? items.Select(item => item!.AsObject()).ToList()
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string Write(List<JsonObject>? results, int length) => results is null
        ? ToolResultForModel.Message([]) + Environment.NewLine + OrchestrationTexts.ResultShortened
        : ToolResultForModel.Message(results.Select(result => Shortened(result, length)));

    /// <summary>The text a result's data is cut from, or null for a result without a frame.</summary>
    private static string? Source(JsonObject result)
    {
        if (result[ToolResultForModel.ResultKey] is not JsonObject frame
            || !frame.ContainsKey(McpUntrustedFrame.FlagKey)
            || frame[McpUntrustedFrame.DataKey] is not { } data)
        {
            return null;
        }

        return IsMarked(result) && data is JsonArray { Count: 1 } blocks && blocks[0] is JsonValue block && block.TryGetValue<string>(out var text)
            ? text
            : ToolResultForModel.Compact(data);
    }

    private static bool IsMarked(JsonObject result) =>
        result[ToolResultForModel.TextKey]?.GetValue<string>().EndsWith(OrchestrationTexts.ResultShortened, StringComparison.Ordinal) == true;

    private static JsonObject Shortened(JsonObject result, int length)
    {
        if (Source(result) is not { } source || source.Length <= length)
        {
            return result;
        }

        var end = length > 0 && char.IsHighSurrogate(source[length - 1]) ? length - 1 : length;
        var copy = result.DeepClone().AsObject();
        copy[ToolResultForModel.ResultKey]![McpUntrustedFrame.DataKey] = new JsonArray(source[..end]);
        if (!IsMarked(copy))
        {
            var said = copy[ToolResultForModel.TextKey]?.GetValue<string>();
            copy[ToolResultForModel.TextKey] = said is null
                ? OrchestrationTexts.ResultShortened
                : said + NoticeSeparator + OrchestrationTexts.ResultShortened;
        }

        return copy;
    }
}
