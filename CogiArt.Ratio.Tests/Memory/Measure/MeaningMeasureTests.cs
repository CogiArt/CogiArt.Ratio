// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.Memory;
using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Api.Infrastructure.Embedding;
using CogiArt.Ratio.Tests.Memory.Embedding;
using Shouldly;

namespace CogiArt.Ratio.Tests.Memory.Measure;

/// <summary>
/// The measurement itself, tried with invented data and the deterministic stand-in model; and the opt-in run over a collection:
/// set RATIO_MEASURE_SET to its golden-set folder (and RATIO_EMBEDDING_MODEL_DIR to measure the real model). The collection is never
/// part of the repository.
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
    public void A_golden_set_folder_is_read_with_its_foreign_questions()
    {
        var folder = Directory.CreateTempSubdirectory("measure-").FullName;
        try
        {
            File.WriteAllText(Path.Combine(folder, "memories.json"),
                """{"memories":[{"id":"m1","lang":"en","kind":"Rule","pair":"P1","pair_type":"amount","text":"T","quote":"Q"}]}""");
            File.WriteAllText(Path.Combine(folder, "filler.json"),
                """{"filler":[{"id":"f1","lang":"en","kind":"Project","text":"F","quote":"G"}]}""");
            File.WriteAllText(Path.Combine(folder, "questions.json"),
                """{"questions":[{"id":"q1","lang":"en","expected":["m1"],"tags":["short"],"query":"A?"}]}""");
            File.WriteAllText(Path.Combine(folder, "unrelated.json"),
                """{"requests":[{"id":"u1","lang":"en","homonym":true,"query":"B?"}]}""");

            var set = MeasureSetFolder.Read(folder);

            set.Items.Select(item => (item.Id, item.Kind, item.Pair, item.PairType))
                .ShouldBe([("m1", "Rule", "P1", "amount"), ("f1", "Project", null, null)]);
            set.Questions.Select(question => (question.Text, question.Expected.Count, question.Homonym))
                .ShouldBe([("A?", 1, false), ("B?", 0, true)]);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Test]
    public async Task Measures_a_golden_set_folder()
    {
        var folder = Environment.GetEnvironmentVariable(SetVariable);
        if (string.IsNullOrWhiteSpace(folder))
        {
            Assert.Ignore($"Set {SetVariable} to a golden-set folder to measure the meaning search.");
        }

        var set = MeasureSetFolder.Read(folder);
        using var real = RealEmbeddingModel.Folder is { } modelFolder
            ? new OnnxEmbeddingModel(modelFolder, TimeProvider.System, new CapturingLogger<OnnxEmbeddingModel>())
            : null;
        IEmbeddingModel model = real is null ? new FakeEmbeddingModel() : real;
        model.IsAvailable.ShouldBeTrue();
        var scores = await MeaningMeasure.ScoreAsync(set, model, CancellationToken.None);

        TestContext.Out.WriteLine(real is null ? "Stand-in model: the numbers say nothing about a real one." : model.ModelId);
        TestContext.Out.WriteLine($"{set.Items.Count} entries, {set.Questions.Count} questions, today's threshold {MemoryMeaningLimits.MinSimilarity}.");
        foreach (var line in MeasureReport.Lines(set, scores))
        {
            TestContext.Out.WriteLine(line);
        }
    }

    private static MeasureScore Score(IReadOnlyList<string> expected, params (string, double)[] items) =>
        new(new MeasureQuestion("en", "question", expected), items);
}
