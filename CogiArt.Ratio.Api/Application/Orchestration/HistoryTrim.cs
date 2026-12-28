// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Llm.Providers;
using CogiArt.Ratio.Api.Domain.Constants;

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// Decides what a continued run carries of the conversation. An exchange starts with a message of the owner and holds everything up to
/// the next one. The newest exchange is kept whole; older ones keep the owner's message, Ratio's texts and of the tool results only
/// Ratio's own lines and ids (<see cref="OlderToolResults"/>), and are added newest first while the caps allow. Calls at the very end
/// without their results (the run stopped before the model got them) count as something missing. Only when the whole still needs too much are the newest tool results shortened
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

        var newest = history.Skip(starts[^1]).ToList();
        var cut = starts[0] > 0 || EndsWithUnansweredCalls(newest[^1]);
        var results = newest.Where(IsToolResults).Sum(message => (long)message.Content.Length);
        var reserve = (long)(maxTokens / HistoryLimits.NewestToolResultsShare) * CharsPerToken;
        var chars = Length(newest) - results + Math.Min(results, reserve);
        var count = newest.Count;
        var older = new List<LLMMessage>();
        for (var index = starts.Count - 2; index >= 0; index--)
        {
            var exchange = history.Skip(starts[index]).Take(starts[index + 1] - starts[index]).ToList();
            var (reduced, missing) = Reduced(exchange);
            if (reduced.Count == 0)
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
            cut |= missing;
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

    private static (List<LLMMessage> Messages, bool Missing) Reduced(List<LLMMessage> exchange)
    {
        var (kept, missing) = OlderToolResults.Of(exchange.Where(IsToolResults));
        var texts = exchange.Where(message => message.Role == HistoryRoles.Assistant)
            .Select(message => WithoutCallsLine(message.Content))
            .Where(text => text.Length > 0)
            .ToList();
        if (texts.Count == 0 && kept.Count == 0)
        {
            return ([], missing);
        }

        List<LLMMessage> messages = [new() { Role = HistoryRoles.User, Content = exchange[0].Content }];
        if (kept.Count > 0)
        {
            messages.Add(new() { Role = HistoryRoles.Assistant, Content = OrchestrationTexts.EarlierCallsLine });
            messages.Add(new() { Role = HistoryRoles.User, Content = ToolResultForModel.Message(kept) });
        }

        var said = texts.Count > 0 ? string.Join(TextSeparator, texts) : OrchestrationTexts.EarlierCallsLine;
        messages.Add(new() { Role = HistoryRoles.Assistant, Content = said });
        return (messages, missing);
    }

    private static bool EndsWithUnansweredCalls(LLMMessage last) =>
        last.Role == HistoryRoles.Assistant && WithoutCallsLine(last.Content) != last.Content;

    private static string WithoutCallsLine(string content)
    {
        var lines = content.Split(LineBreak);
        return lines[^1].StartsWith(OrchestrationTexts.ToolCallsOpening, StringComparison.Ordinal)
            ? string.Join(LineBreak, lines[..^1]).TrimEnd()
            : content;
    }
}
