// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Llm.Providers;

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// Cuts a carried conversation from the front so that a new run has room to answer. Only whole exchanges go: an exchange starts with
/// a message of the owner and holds everything up to the next one, so a tool call never loses its result. The conversation's mark for
/// foreign content is not part of the history and stays.
/// </summary>
public static class HistoryTrim
{
    /// <summary>The rough size of a token, as the run's budget estimates it.</summary>
    public const int CharsPerToken = 4;

    private const string UserRole = "user";

    /// <param name="history">The carried messages, oldest first</param>
    /// <param name="maxTokens">The most the kept messages may need</param>
    /// <returns>The newest whole exchanges that fit; empty when not even the last one does</returns>
    public static List<LLMMessage> Within(IReadOnlyList<LLMMessage> history, int maxTokens)
    {
        var start = history.Count;
        var chars = 0L;
        for (var index = history.Count - 1; index >= 0; index--)
        {
            chars += history[index].Content.Length;
            if (chars / CharsPerToken > maxTokens)
            {
                break;
            }

            if (history[index].Role == UserRole
                && !history[index].Content.StartsWith(OrchestrationTexts.ToolResultsHeader, StringComparison.Ordinal))
            {
                start = index;
            }
        }

        return history.Skip(start).ToList();
    }
}
