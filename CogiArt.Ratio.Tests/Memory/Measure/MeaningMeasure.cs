// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.Memory;
using CogiArt.Ratio.Api.Domain.Constants;

namespace CogiArt.Ratio.Tests.Memory.Measure;

/// <summary>
/// The measurement of the meaning search, in memory and without a database: cosine similarity as pgvector computes it, the places
/// of the product (<see cref="MemoryMeaningLimits.MaxItems"/>), and the best threshold: the most questions found while at most
/// <see cref="FalseShareLimit"/> of the foreign questions still get an item; among equals the highest one.
/// </summary>
internal static class MeaningMeasure
{
    internal const double FalseShareLimit = 0.05;

    internal static async Task<IReadOnlyList<MeasureScore>> ScoreAsync(
        MeasureSet set, IEmbeddingModel model, CancellationToken cancellationToken)
    {
        var items = new List<(string Id, float[] Vector)>();
        foreach (var item in set.Items)
        {
            var text = MemoryEmbeddingText.Of(new MemoryEmbeddingSource(Guid.Empty, item.Text, item.Quote, null, null));
            items.Add((item.Id, await model.EmbedItemAsync(text, cancellationToken)));
        }

        var scores = new List<MeasureScore>();
        foreach (var question in set.Questions)
        {
            var query = await model.EmbedQueryAsync(question.Text, cancellationToken);
            scores.Add(new MeasureScore(question, items.Select(item => (item.Id, Cosine(query, item.Vector))).ToList()));
        }

        return scores;
    }

    internal static MeasureRow At(string language, IReadOnlyList<MeasureScore> scores, double threshold)
    {
        int questions = 0, found = 0, foreign = 0, falseHits = 0;
        foreach (var score in scores)
        {
            var chosen = Closest(score, MemoryMeaningLimits.MaxItems).Where(item => item.Similarity >= threshold)
                .Select(item => item.ItemId)
                .ToList();
            if (score.Question.Expected.Count == 0)
            {
                foreign++;
                falseHits += chosen.Count > 0 ? 1 : 0;
                continue;
            }

            questions++;
            found += chosen.Any(score.Question.Expected.Contains) ? 1 : 0;
        }

        return new MeasureRow(language, threshold, questions, found, foreign, falseHits);
    }

    /// <returns>The best row, or null when no threshold that occurs keeps the foreign questions within the limit</returns>
    internal static MeasureRow? Best(string language, IReadOnlyList<MeasureScore> scores) =>
        scores.Select(Turn).Where(value => value is not null).Select(value => value!.Value).Distinct()
            .Select(threshold => At(language, scores, threshold))
            .Where(row => row.FalseHits <= row.Foreign * FalseShareLimit)
            .OrderByDescending(row => row.Found).ThenByDescending(row => row.Threshold)
            .FirstOrDefault();

    /// <summary>How many questions have an expected entry among the <paramref name="places"/> closest ones, without any cut-off.</summary>
    internal static int InFirst(IReadOnlyList<MeasureScore> scores, int places) =>
        scores.Count(score => Closest(score, places).Any(item => score.Question.Expected.Contains(item.ItemId)));

    /// <summary>The only similarity of a question at which its outcome changes: of the expected entry, or of the closest for a foreign one.</summary>
    private static double? Turn(MeasureScore score)
    {
        var closest = Closest(score, MemoryMeaningLimits.MaxItems);
        if (score.Question.Expected.Count == 0)
        {
            return closest.Count > 0 ? closest[0].Similarity : null;
        }

        var expected = closest.Where(item => score.Question.Expected.Contains(item.ItemId)).ToList();
        return expected.Count > 0 ? expected[0].Similarity : null;
    }

    private static List<(string ItemId, double Similarity)> Closest(MeasureScore score, int places) =>
        score.Items.OrderByDescending(item => item.Similarity).ThenBy(item => item.ItemId, StringComparer.Ordinal).Take(places).ToList();

    private static double Cosine(float[] first, float[] second)
    {
        double product = 0, firstLength = 0, secondLength = 0;
        for (var index = 0; index < first.Length; index++)
        {
            product += first[index] * second[index];
            firstLength += first[index] * first[index];
            secondLength += second[index] * second[index];
        }

        return firstLength == 0 || secondLength == 0 ? 0 : product / Math.Sqrt(firstLength * secondLength);
    }
}
