// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Nodes;
using CogiArt.Common.Api.Llm.Providers;
using CogiArt.Ratio.Api.Domain.Constants;

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// What of the tool results of an older exchange is carried on: every result without a frame (only Ratio's or the library's own fixed
/// texts) as it is, and of a framed result only the order or job id Ratio had put beside the frame (<see cref="DictorOrderReference"/>),
/// with Ratio's fixed text. Nothing is copied out of a frame, and an id is carried only when it is a canonical GUID.
/// </summary>
internal static class OlderToolResults
{
    /// <param name="messages">The results messages of the exchange, in order</param>
    /// <returns>The results to carry, and true when a framed or unreadable result is missing in them</returns>
    public static (List<JsonObject> Kept, bool Missing) Of(IEnumerable<LLMMessage> messages)
    {
        var kept = new List<JsonObject>();
        var missing = false;
        foreach (var message in messages)
        {
            if (ToolResultForModel.Read(message.Content) is not { } results)
            {
                missing = true;
                continue;
            }

            foreach (var result in results)
            {
                if (!result.ContainsKey(ToolResultForModel.ResultKey))
                {
                    kept.Add(result);
                    continue;
                }

                missing = true;
                if (Reference(result, DictorJobProtocol.OrderIdKey, OrchestrationTexts.OrderKept) is { } order)
                {
                    kept.Add(order);
                }
                else if (Reference(result, DictorJobProtocol.JobIdKey, OrchestrationTexts.RunningJobKept) is { } job)
                {
                    kept.Add(job);
                }
            }
        }

        return (kept, missing);
    }

    private static JsonObject? Reference(JsonObject result, string key, string text) => DraftListSplit.CanonicalId(result[key]) is { } id
        ? new JsonObject
        {
            [ToolResultForModel.ToolKey] = result[ToolResultForModel.ToolKey]?.DeepClone(),
            [ToolResultForModel.OutcomeKey] = result[ToolResultForModel.OutcomeKey]?.DeepClone(),
            [key] = id,
            [ToolResultForModel.TextKey] = text,
        }
        : null;
}
