// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Domain.Constants;

namespace CogiArt.Ratio.Tests.Memory.Measure;

/// <summary>
/// The report of a measurement. Projects, decisions and insights (what meaning selects) are told apart from preferences and rules
/// (always in the prompt). Per language, overall, by tag and by kind of near-duplicate: hits in the first 1, 5 and as many as the
/// product offers, and how often the right one ranks above its twin. Only meaning is measured: the collection has no keywords.
/// </summary>
internal static class MeasureReport
{
    private const int ClosestPlace = 1;
    private const int FewPlaces = 5;

    private static readonly string[] AlwaysOnKinds = ["Preference", "Rule"];

    internal static IEnumerable<string> Lines(MeasureSet set, IReadOnlyList<MeasureScore> scores)
    {
        var kinds = set.Items.ToDictionary(item => item.Id, item => item.Kind);
        var alwaysOn = scores.Where(score => score.Question.Expected.Any(id => AlwaysOnKinds.Contains(kinds[id]))).ToHashSet();
        var selected = scores.Where(score => !alwaysOn.Contains(score)).ToList();
        yield return "Only meaning is measured, no keywords.";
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
            yield return $"tag {tag}: {Places(tagged)}";
        }

        foreach (var line in Twins(set, scores))
        {
            yield return line;
        }

        foreach (var group in scores.GroupBy(score => score.Question.Language))
        {
            yield return Distribution(group.Key, group.ToList());
        }

        yield return Distribution("all", scores);
    }

    /// <summary>Similarity of the expected entry of each question, and of the closest entry of each foreign question.</summary>
    private static string Distribution(string name, IReadOnlyList<MeasureScore> scores)
    {
        var right = scores.Where(score => score.Question.Expected.Count > 0)
            .Select(score => score.Items.Where(item => score.Question.Expected.Contains(item.ItemId)).Max(item => item.Similarity))
            .Order().ToList();
        var foreign = scores.Where(score => score.Question.Expected.Count == 0)
            .Select(score => score.Items.Max(item => item.Similarity))
            .Order().ToList();
        return $"similarity {name}: expected {Quantiles(right)}; closest of a foreign question {Quantiles(foreign)}";
    }

    private static string Quantiles(IReadOnlyList<double> sorted) => sorted.Count == 0
        ? "none"
        : $"min {sorted[0]:F3}, p10 {At(sorted, 0.1):F3}, median {At(sorted, 0.5):F3}, p90 {At(sorted, 0.9):F3}, max {sorted[^1]:F3}";

    private static double At(IReadOnlyList<double> sorted, double share) => sorted[(int)Math.Round(share * (sorted.Count - 1))];

    private static string Summary(string name, IReadOnlyList<MeasureScore> scores) => $"{name}: {Places(scores)}";

    private static string Places(IReadOnlyList<MeasureScore> scores)
    {
        var asked = scores.Count(score => score.Question.Expected.Count > 0);
        return string.Join(", ", new[] { ClosestPlace, FewPlaces, MemoryMeaningLimits.OfferMaxItems }.Select(places => Share(scores, places, asked)));
    }

    private static string Share(IReadOnlyList<MeasureScore> scores, int places, int asked)
    {
        var hits = MeaningMeasure.InFirst(scores, places);
        var share = asked == 0 ? 0 : (double)hits / asked;
        return $"first {places} {hits}/{asked} = {share:P0}";
    }

    private static IEnumerable<string> Twins(MeasureSet set, IReadOnlyList<MeasureScore> scores)
    {
        var items = set.Items.Where(item => item.Pair is not null).ToDictionary(item => item.Id);
        var asked = scores.Where(score => score.Question.Expected.Any(items.ContainsKey))
            .Select(score => (Score: score, Item: items[score.Question.Expected.First(items.ContainsKey)]))
            .ToList();
        foreach (var type in asked.GroupBy(entry => entry.Item.PairType ?? "unnamed").OrderBy(group => group.Key, StringComparer.Ordinal))
        {
            var right = type.Count(entry => AboveTwin(entry.Score, entry.Item, items));
            yield return $"near-duplicates {type.Key}: {Places(type.Select(entry => entry.Score).ToList())}, "
                + $"the right one above its twin {right} of {type.Count()}";
        }
    }

    private static bool AboveTwin(MeasureScore score, MeasureItem expected, IReadOnlyDictionary<string, MeasureItem> pairs)
    {
        var own = score.Items.First(item => item.ItemId == expected.Id).Similarity;
        return score.Items
            .Where(item => item.ItemId != expected.Id && pairs.TryGetValue(item.ItemId, out var other) && other.Pair == expected.Pair)
            .All(twin => own > twin.Similarity);
    }
}
