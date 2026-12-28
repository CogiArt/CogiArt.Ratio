// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Llm.Providers;
using CogiArt.Ratio.Api.Domain.Constants;

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// Decides what a continued run carries of the conversation. An exchange starts with a message of the owner and holds everything up to
/// the next one. The newest exchange is kept whole; older ones keep the owner's message and Ratio's texts without any tool traffic and
/// are added newest first while the caps allow. Only when the whole still needs too much are the newest tool results shortened
/// (<see cref="ToolResultShortening"/>). The conversation's mark for foreign content is not part of the history and stays.
/// </summary>
public static class HistoryTrim
{
    /// <summary>The rough size of a token, as the run's budget estimates it.</summary>
    public const int CharsPerToken = 4;

    private const char LineBreak = '\n';
    private const string TextSeparator = "\n\n";

    /// <summary>The most tokens a carried conversation may need in a run with this budget.</summary>
    /// <param name="maxRunTokens">The token budget of a run</param>
    public static int Cap(int maxRunTokens) => Math.Min(HistoryLimits.MaxTokens, maxRunTokens / HistoryLimits.RunBudgetShare);

    /// <param name="history">The messages of the earlier run, oldest first; not changed</param>
    /// <param name="maxMessages">The most messages carried; the newest exchange passes it, only 0 carries nothing</param>
    /// <param name="maxTokens">The most the carried messages may need (<see cref="Cap"/>); the newest exchange is kept beyond it</param>
    public static CarriedHistory Carry(IReadOnlyList<LLMMessage> history, int maxMessages, int maxTokens)
    {
        var starts = Enumerable.Range(0, history.Count).Where(index => IsOwnerMessage(history[index])).ToList();
        if (maxMessages == 0 || starts.Count == 0)
        {
            return new CarriedHistory([], history.Count > 0);
        }

        var cut = starts[0] > 0;
        var newest = history.Skip(starts[^1]).ToList();
        var results = newest.Where(IsToolResults).Sum(message => (long)message.Content.Length);
        var reserve = (long)(maxTokens / HistoryLimits.NewestToolResultsShare) * CharsPerToken;
        var chars = Length(newest) - results + Math.Min(results, reserve);
        var count = newest.Count;
        var older = new List<LLMMessage>();
        for (var index = starts.Count - 2; index >= 0; index--)
        {
            var exchange = history.Skip(starts[index]).Take(starts[index + 1] - starts[index]).ToList();
            if (WithoutToolTraffic(exchange) is not { } reduced)
            {
                cut = true;
                continue;
            }

            count += reduced.Count;
            chars += Length(reduced);
            if (count > maxMessages || chars / CharsPerToken > maxTokens)
            {
                cut = true;
                break;
            }

            older.InsertRange(0, reduced);
            cut |= exchange.Any(IsToolResults);
        }

        List<LLMMessage> messages = [.. older, .. newest];
        if (Length(messages) / CharsPerToken > maxTokens)
        {
            cut |= ToolResultShortening.Apply(messages, older.Count, maxTokens);
        }

        return new CarriedHistory(messages, cut);
    }

    /// <summary>True for a message that holds the results of the model's tool calls.</summary>
    internal static bool IsToolResults(LLMMessage message) =>
        message.Role == HistoryRoles.User && message.Content.StartsWith(OrchestrationTexts.ToolResultsHeader, StringComparison.Ordinal);

    internal static long Length(IEnumerable<LLMMessage> messages) => messages.Sum(message => (long)message.Content.Length);

    private static bool IsOwnerMessage(LLMMessage message) => message.Role == HistoryRoles.User && !IsToolResults(message);

    private static List<LLMMessage>? WithoutToolTraffic(List<LLMMessage> exchange)
    {
        var texts = exchange.Where(message => message.Role == HistoryRoles.Assistant)
            .Select(message => WithoutCallsLine(message.Content))
            .Where(text => text.Length > 0)
            .ToList();
        return texts.Count == 0
            ? null
            :
            [
                new LLMMessage { Role = HistoryRoles.User, Content = exchange[0].Content },
                new LLMMessage { Role = HistoryRoles.Assistant, Content = string.Join(TextSeparator, texts) },
            ];
    }

    private static string WithoutCallsLine(string content)
    {
        var lines = content.Split(LineBreak);
        return lines[^1].StartsWith(OrchestrationTexts.ToolCallsOpening, StringComparison.Ordinal)
            ? string.Join(LineBreak, lines[..^1]).TrimEnd()
            : content;
    }
}
