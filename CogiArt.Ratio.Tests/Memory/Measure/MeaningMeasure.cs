// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.Memory;

namespace CogiArt.Ratio.Tests.Memory.Measure;

/// <summary>
/// The measurement of the meaning search, in memory and without a database: cosine similarity as pgvector computes it, and how
/// often an expected item is among the closest ones. It measures one search per question, not the two of a follow-up.
/// </summary>
internal static class MeaningMeasure
{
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

    /// <summary>How many questions have an expected entry among the <paramref name="places"/> closest ones, without any cut-off.</summary>
    internal static int InFirst(IReadOnlyList<MeasureScore> scores, int places) =>
        scores.Count(score => Closest(score, places).Any(item => score.Question.Expected.Contains(item.ItemId)));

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
