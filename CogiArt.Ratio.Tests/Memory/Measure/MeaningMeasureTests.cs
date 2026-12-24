// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using CogiArt.Ratio.Api.Domain.Constants;
using Shouldly;

namespace CogiArt.Ratio.Tests.Memory.Measure;

/// <summary>
/// The measurement itself, tried with invented data and the deterministic stand-in model; and the opt-in run over a collection:
/// set RATIO_MEASURE_SET to its file. The collection is never part of the repository.
/// </summary>
[TestFixture]
public class MeaningMeasureTests
{
    private const string SetVariable = "RATIO_MEASURE_SET";

    private static readonly IReadOnlyList<MeasureScore> Scores =
    [
        Score(["a"], ("a", 0.9), ("b", 0.2)),
        Score(["b"], ("a", 0.5), ("b", 0.6)),
        Score([], ("a", 0.55), ("b", 0.1)),
    ];

    [Test]
    public void A_row_counts_found_questions_and_false_hits_at_a_threshold()
    {
        MeaningMeasure.At("en", Scores, 0.5).ShouldBe(new MeasureRow("en", 0.5, 2, 2, 1, 1));
        MeaningMeasure.At("en", Scores, 0.7).ShouldBe(new MeasureRow("en", 0.7, 2, 1, 1, 0));
    }

    [Test]
    public void An_expected_item_outside_the_meaning_places_is_not_found()
    {
        var crowded = Score(["e"], ("a", 0.9), ("b", 0.8), ("c", 0.7), ("e", 0.6));

        MemoryMeaningLimits.MaxItems.ShouldBe(3);
        MeaningMeasure.At("en", [crowded], 0.5).Found.ShouldBe(0);
    }

    [Test]
    public void The_best_threshold_finds_the_most_without_matching_a_foreign_question() =>
        MeaningMeasure.Best("en", Scores).ShouldBe(new MeasureRow("en", 0.6, 2, 2, 1, 0));

    [Test]
    public void Without_a_fitting_threshold_there_is_no_best_one() =>
        MeaningMeasure.Best("en", [Score([], ("a", 0.9))]).ShouldBeNull();

    [Test]
    public async Task The_stand_in_model_measures_an_invented_collection()
    {
        var set = new MeasureSet(
            [new("invoice", "Invoices go out on Friday.", "Rechnungen freitags."), new("report", "Reports are written in French.", "Berichte französisch.")],
            [new("en", "Invoices go out on Friday?", ["invoice"]), new("en", "Zebras like grass", [])]);

        var scores = await MeaningMeasure.ScoreAsync(set, new FakeEmbeddingModel(), CancellationToken.None);

        var best = MeaningMeasure.Best("en", scores).ShouldNotBeNull();
        (best.Found, best.FalseHits).ShouldBe((1, 0));
    }

    [Test]
    public async Task Measures_a_collection_from_a_file()
    {
        var path = Environment.GetEnvironmentVariable(SetVariable);
        if (string.IsNullOrWhiteSpace(path))
        {
            Assert.Ignore($"Set {SetVariable} to the file of a collection to measure the meaning search.");
        }

        var set = JsonSerializer.Deserialize<MeasureSet>(
            await File.ReadAllTextAsync(path), new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
        var scores = await MeaningMeasure.ScoreAsync(set, new FakeEmbeddingModel(), CancellationToken.None);

        TestContext.Out.WriteLine("Stand-in model: the numbers say nothing about a real one.");
        foreach (var language in scores.GroupBy(score => score.Question.Language).Select(group => (group.Key, Scores: group.ToList())))
        {
            var current = MeaningMeasure.At(language.Key, language.Scores, MemoryMeaningLimits.MinSimilarity);
            TestContext.Out.WriteLine($"{language.Key} at today's threshold: {current}");
            TestContext.Out.WriteLine($"{language.Key} best: {MeaningMeasure.Best(language.Key, language.Scores)?.ToString() ?? "none"}");
        }

        TestContext.Out.WriteLine($"all best: {MeaningMeasure.Best("all", scores)?.ToString() ?? "none"}");
    }

    private static MeasureScore Score(IReadOnlyList<string> expected, params (string, double)[] items) =>
        new(new MeasureQuestion("en", "question", expected), items);
}
