// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Api.Domain.Memory;

namespace CogiArt.Ratio.Api.Application.Memory;

/// <summary>
/// The keyword selection of stage 2 (design 7): the owner's active anchored items (project, decision) whose keywords occur in the owner's
/// SPEECH (heard text included) of the conversation (directly consecutive speech segments of one message are one text, joined by a space), never in other segment kinds, tool results or answers (guard <c>MemorySelectionGuardTests</c>).
/// Items with a hit in the newest message come first, then the higher weight rounded to nine decimals so that equal sums are a tie (a matched keyword weighs 1/df, df = the number of the
/// owner's active anchored items with a keyword of the same match key), then the most recently changed, then the id. Pure: no store,
/// no clock, no model. Called only by the pass's input builder and the run loop.
/// </summary>
public static class MemorySelection
{
    private const char RunSeparator = ' ';

    /// <param name="activeItems">The owner's active items (any kind; only anchored ones are considered)</param>
    /// <param name="ownerMessages">The segments of the owner's messages of the conversation, oldest first; the last is the newest</param>
    /// <param name="maxItems">The most items returned (every anchored item in a run, 10 in the pass)</param>
    public static MemorySelectionResult Select(
        IReadOnlyList<MemoryItem> activeItems, IReadOnlyList<IReadOnlyList<MessageSegment>> ownerMessages, int maxItems)
    {
        if (ownerMessages.Count == 0)
        {
            return new MemorySelectionResult([], false);
        }

        var anchored = activeItems.Where(item => MemoryKinds.IsAnchored(item.Kind)).ToList();
        var frequency = anchored
            .SelectMany(item => item.Keywords.Select(MemoryKeywordMatch.Key).Distinct(StringComparer.Ordinal))
            .GroupBy(key => key, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.Count(), StringComparer.Ordinal);
        var newest = SpeechTokens(ownerMessages[^1]);
        var earlier = ownerMessages.Take(ownerMessages.Count - 1).SelectMany(SpeechTokens).ToList();
        var matches = new List<MemorySelectionMatch>();
        foreach (var item in anchored)
        {
            var matched = new List<string>();
            var inNewest = false;
            var weight = 0d;
            foreach (var keyword in item.Keywords)
            {
                var tokens = MemoryKeywordMatch.Tokens(keyword);
                var hitNewest = newest.Any(segment => MemoryKeywordMatch.Matches(tokens, segment));
                if (!hitNewest && !earlier.Any(segment => MemoryKeywordMatch.Matches(tokens, segment)))
                {
                    continue;
                }

                matched.Add(keyword);
                inNewest |= hitNewest;
                weight += 1d / frequency[MemoryKeywordMatch.Key(keyword)];
            }

            if (matched.Count > 0)
            {
                matches.Add(new MemorySelectionMatch(item, inNewest, Math.Round(weight, MemoryLimits.WeightRoundingDecimals), matched));
            }
        }

        var ranked = matches
            .OrderByDescending(match => match.InNewest)
            .ThenByDescending(match => match.Weight)
            .ThenByDescending(match => match.Item.ChangedUtc)
            .ThenBy(match => match.Item.Id)
            .ToList();
        return new MemorySelectionResult(ranked.Take(maxItems).ToList(), ranked.Count > maxItems);
    }

    private static List<IReadOnlyList<string>> SpeechTokens(IEnumerable<MessageSegment> message)
    {
        var runs = new List<IReadOnlyList<string>>();
        var current = new List<string>();
        foreach (var segment in message)
        {
            if (segment.IsOwnersRequest)
            {
                current.Add(segment.Text);
                continue;
            }

            FlushRun(current, runs);
        }

        FlushRun(current, runs);
        return runs;
    }

    private static void FlushRun(List<string> run, List<IReadOnlyList<string>> runs)
    {
        if (run.Count > 0)
        {
            runs.Add(MemoryKeywordMatch.Tokens(string.Join(RunSeparator, run)));
            run.Clear();
        }
    }
}
