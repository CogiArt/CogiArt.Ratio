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
    public void A_question_counts_as_found_when_an_expected_item_is_among_the_places()
    {
        MeaningMeasure.InFirst(Scores, 1).ShouldBe(2);
        MeaningMeasure.InFirst([Score([], ("a", 0.9))], 1).ShouldBe(0);
    }

    [Test]
    public void An_expected_item_outside_the_offered_places_is_not_found()
    {
        var crowded = Score(["k"], [.. Enumerable.Range(0, 10).Select(index => (((char)('a' + index)).ToString(), 0.9 - index / 100.0)), ("k", 0.1)]);

        MemoryMeaningLimits.OfferMaxItems.ShouldBe(10);
        MeaningMeasure.InFirst([crowded], MemoryMeaningLimits.OfferMaxItems).ShouldBe(0);
        MeaningMeasure.InFirst([crowded], MemoryMeaningLimits.OfferMaxItems + 1).ShouldBe(1);
    }

    [Test]
    public async Task The_stand_in_model_measures_an_invented_collection()
    {
        var set = new MeasureSet(
            [new("invoice", "Invoices go out on Friday.", "Rechnungen freitags."), new("report", "Reports are written in French.", "Berichte französisch.")],
            [new("en", "Invoices go out on Friday?", ["invoice"]), new("en", "Zebras like grass", [])]);

        var scores = await MeaningMeasure.ScoreAsync(set, new FakeEmbeddingModel(), CancellationToken.None);

        MeaningMeasure.InFirst(scores, 1).ShouldBe(1);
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
        TestContext.Out.WriteLine($"{set.Items.Count} entries, {set.Questions.Count} questions.");
        foreach (var line in MeasureReport.Lines(set, scores))
        {
            TestContext.Out.WriteLine(line);
        }
    }

    private static MeasureScore Score(IReadOnlyList<string> expected, params (string, double)[] items) =>
        new(new MeasureQuestion("en", "question", expected), items);
}
