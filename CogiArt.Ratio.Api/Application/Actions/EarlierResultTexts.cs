// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using System.Text.Json.Nodes;
using CogiArt.Common.Api.Llm.Providers;
using CogiArt.Common.Api.Mcp.Tools;
using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Domain.Constants;

namespace CogiArt.Ratio.Api.Application.Actions;

/// <summary>
/// The texts of earlier results exactly as the model got them: the values in the data of the framed results of the history's result
/// messages (so never a withheld one), JSON carried as text read too, and the order and job numbers that older exchanges keep.
/// Ratio's own sentences and the frame around the data are left out. The data is another app's: a value or a JSON text that parses but
/// cannot be read (a doubled key, a lone surrogate) costs only what is inside it.
/// </summary>
internal static class EarlierResultTexts
{
    private const int MaxDepth = 16;
    private const char ObjectStart = '{';
    private const char ListStart = '[';

    public static IReadOnlyList<string> Of(IEnumerable<LLMMessage> history)
    {
        var texts = new List<string>();
        foreach (var message in history.Where(HistoryTrim.IsToolResults))
        {
            foreach (var result in ToolResultForModel.Read(message.Content) ?? [])
            {
                Readable(() =>
                {
                    Collect(result[DictorJobProtocol.OrderIdKey], texts, 0);
                    Collect(result[DictorJobProtocol.JobIdKey], texts, 0);
                    Collect((result[ToolResultForModel.ResultKey] as JsonObject)?[McpUntrustedFrame.DataKey], texts, 0);
                });
            }
        }

        return texts;
    }

    private static void Collect(JsonNode? node, List<string> texts, int depth)
    {
        if (depth <= MaxDepth)
        {
            Readable(() => Walk(node, texts, depth));
        }
    }

    private static void Readable(Action read) => DictorJobStatus.Safely<object>(() =>
    {
        read();
        return null;
    });

    private static void Walk(JsonNode? node, List<string> texts, int depth)
    {
        switch (node)
        {
            case JsonObject value:
                foreach (var property in value)
                {
                    Collect(property.Value, texts, depth + 1);
                }

                break;
            case JsonArray items:
                foreach (var item in items)
                {
                    Collect(item, texts, depth + 1);
                }

                break;
            case JsonValue leaf when leaf.TryGetValue<string>(out var text):
                texts.Add(text);
                Collect(Parsed(text), texts, depth + 1);
                break;
            case JsonValue leaf when leaf.GetValueKind() == JsonValueKind.Number:
                texts.Add(leaf.ToJsonString());
                break;
        }
    }

    private static JsonNode? Parsed(string text)
    {
        var trimmed = text.AsSpan().TrimStart();
        return trimmed.Length > 0 && trimmed[0] is ObjectStart or ListStart ? DictorJobStatus.Safely(() => JsonNode.Parse(text)) : null;
    }
}
