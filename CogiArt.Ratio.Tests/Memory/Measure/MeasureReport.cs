// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Domain.Constants;

namespace CogiArt.Ratio.Tests.Memory.Measure;

/// <summary>
/// The report of a measurement. Projects, decisions and insights (what meaning selects) are told apart from preferences and rules
/// (always in the prompt). Per language: hits in the first 3 and 6 without a cut-off, hits and foreign questions that got an entry at
/// today's threshold, and the best threshold; then the same overall, by tag, homonyms, and how often a near-duplicate ranks above its twin.
/// </summary>
internal static class MeasureReport
{
    private static readonly string[] AlwaysOnKinds = ["Preference", "Rule"];

    internal static IEnumerable<string> Lines(MeasureSet set, IReadOnlyList<MeasureScore> scores)
    {
        var kinds = set.Items.ToDictionary(item => item.Id, item => item.Kind);
        var alwaysOn = scores.Where(score => score.Question.Expected.Any(id => AlwaysOnKinds.Contains(kinds[id]))).ToHashSet();
        var selected = scores.Where(score => !alwaysOn.Contains(score)).ToList();
        foreach (var group in selected.GroupBy(score => score.Question.Language))
        {
            yield return Summary(group.Key, group.ToList());
        }

        yield return Summary("all", selected);
        if (alwaysOn.Count > 0)
        {
            yield return Summary("preference and rule", [.. alwaysOn, .. scores.Where(score => score.Question.Expected.Count == 0)]);
        }

        foreach (var tag in selected.SelectMany(score => score.Question.Tags ?? []).Distinct().Order(StringComparer.Ordinal))
        {
            var tagged = selected.Where(score => score.Question.Tags?.Contains(tag) == true).ToList();
            yield return $"tag {tag}: first 3 {MeaningMeasure.InFirst(tagged, 3)}, first 6 {MeaningMeasure.InFirst(tagged, 6)} of {tagged.Count}";
        }

        var homonyms = scores.Where(score => score.Question.Homonym).ToList();
        yield return $"homonyms with an entry at today's threshold: {MeaningMeasure.At("all", homonyms, MemoryMeaningLimits.MinSimilarity).FalseHits} of {homonyms.Count}";
        yield return Twins(set, scores);
    }

    private static string Summary(string name, IReadOnlyList<MeasureScore> scores)
    {
        var today = MeaningMeasure.At(name, scores, MemoryMeaningLimits.MinSimilarity);
        var best = MeaningMeasure.Best(name, scores);
        var bestText = best is null ? "none" : $"{best.Threshold:F3} (found {best.Found}, foreign with an entry {best.FalseHits})";
        return $"{name}: first 3 {MeaningMeasure.InFirst(scores, 3)}, first 6 {MeaningMeasure.InFirst(scores, 6)} of {today.Questions}; "
            + $"today found {today.Found}, foreign with an entry {today.FalseHits} of {today.Foreign}; best threshold {bestText}";
    }

    private static string Twins(MeasureSet set, IReadOnlyList<MeasureScore> scores)
    {
        var pairs = set.Items.Where(item => item.Pair is not null).ToDictionary(item => item.Id, item => item.Pair);
        int asked = 0, right = 0;
        foreach (var score in scores.Where(score => score.Question.Expected.Any(pairs.ContainsKey)))
        {
            var expected = score.Question.Expected.First(pairs.ContainsKey);
            var own = score.Items.First(item => item.ItemId == expected).Similarity;
            asked++;
            right += score.Items.Where(item => item.ItemId != expected && pairs.GetValueOrDefault(item.ItemId) == pairs[expected])
                .All(twin => own > twin.Similarity) ? 1 : 0;
        }

        return $"near-duplicates: the right one above its twin {right} of {asked}";
    }
}
