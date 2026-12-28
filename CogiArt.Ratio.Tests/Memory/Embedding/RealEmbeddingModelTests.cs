// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Text.Json;
using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Api.Infrastructure.Embedding;
using CogiArt.Ratio.Tests.Architecture;
using Shouldly;

namespace CogiArt.Ratio.Tests.Memory.Embedding;

/// <summary>
/// The model itself, run only when RATIO_EMBEDDING_MODEL_DIR names its folder (CI on Linux does): the vectors of Python, their
/// size and length, the cut at the token limit, release and reload, and the first question under a short time limit.
/// </summary>
[TestFixture]
[NonParallelizable]
public class RealEmbeddingModelTests
{
    private const string ReferenceFile = "reference-vectors.json";
    private const float SameVector = 0.9999f;
    private const float UnitTolerance = 0.0001f;

    private readonly CapturingLogger<OnnxEmbeddingModel> _logger = new();
    private string _folder = null!;

    [SetUp]
    public void SetUp()
    {
        if (RealEmbeddingModel.Folder is not { } folder)
        {
            Assert.Ignore($"Set {RealEmbeddingModel.Variable} to the model folder to run the model.");
            return;
        }

        _folder = folder;
    }

    [Test]
    public void The_folder_passes_the_check() => new EmbeddingModelFiles(_folder).Problem().ShouldBeNull();

    [Test]
    public void Token_ids_and_vectors_are_those_of_python()
    {
        using var session = new OnnxEmbeddingSession(_folder);
        var references = References();

        references.Count.ShouldBeGreaterThan(5);
        foreach (var reference in references)
        {
            session.TokenIds(reference.Text, EmbeddingCut.KeepStart).ShouldBe(reference.Ids, reference.Text);
            var vector = session.Embed(reference.Text, EmbeddingCut.KeepStart);
            vector.Length.ShouldBe(MemoryEmbeddingLimits.Dimension);
            Dot(vector, vector).ShouldBe(1f, UnitTolerance);
            Dot(vector, reference.Vector).ShouldBeGreaterThanOrEqualTo(SameVector, reference.Text);
        }
    }

    [TestCase(EmbeddingCut.KeepStart)]
    [TestCase(EmbeddingCut.KeepEnd)]
    public void A_long_text_is_cut_at_the_token_limit_and_keeps_its_start_and_end_token(EmbeddingCut cut)
    {
        using var session = new OnnxEmbeddingSession(_folder);
        var text = string.Join(' ', Enumerable.Repeat("Der Vertrag mit dem Lieferanten läuft aus.", 500));
        var shortIds = session.TokenIds("Vertrag", cut);

        var ids = session.TokenIds(text, cut);

        ids.Length.ShouldBe(EmbeddingModelPins.MaxTokens);
        ids[0].ShouldBe(shortIds[0]);
        ids[^1].ShouldBe(shortIds[^1]);
        var watch = Stopwatch.StartNew();
        session.Embed(text, cut).Length.ShouldBe(MemoryEmbeddingLimits.Dimension);
        TestContext.Out.WriteLine($"{EmbeddingModelPins.MaxTokens} tokens: {watch.ElapsedMilliseconds} ms");
    }

    [Test]
    public void A_question_keeps_the_newest_words_and_an_entry_the_first_ones()
    {
        using var session = new OnnxEmbeddingSession(_folder);
        var middle = string.Join(' ', Enumerable.Repeat("Der Vertrag mit dem Lieferanten läuft aus.", 500));
        var one = $"Rechnungen am Freitag. {middle} Wann beginnt der Urlaub?";
        var otherEnd = $"Rechnungen am Freitag. {middle} Wer liefert das Papier?";
        var otherStart = $"Die Miete ist fällig. {middle} Wann beginnt der Urlaub?";

        session.TokenIds(one, EmbeddingCut.KeepEnd).ShouldBe(session.TokenIds(otherStart, EmbeddingCut.KeepEnd));
        session.TokenIds(one, EmbeddingCut.KeepEnd).ShouldNotBe(session.TokenIds(otherEnd, EmbeddingCut.KeepEnd));
        session.TokenIds(one, EmbeddingCut.KeepStart).ShouldBe(session.TokenIds(otherEnd, EmbeddingCut.KeepStart));
        session.TokenIds(one, EmbeddingCut.KeepStart).ShouldNotBe(session.TokenIds(otherStart, EmbeddingCut.KeepStart));
    }

    [Test]
    public async Task It_is_released_when_idle_and_gives_the_same_vector_after_reloading()
    {
        var clock = new IdleClock();
        using var model = new OnnxEmbeddingModel(_folder, clock, _logger);
        var before = await model.EmbedItemAsync("The contract ends in March.", CancellationToken.None);

        clock.Advance(EmbeddingModelPins.IdleUnload);
        model.IsLoaded.ShouldBeFalse();
        var after = await model.EmbedItemAsync("The contract ends in March.", CancellationToken.None);

        after.ShouldBe(before);
        model.IsLoaded.ShouldBeTrue();
    }

    [Test]
    public async Task The_first_question_may_give_up_while_the_model_goes_on_loading()
    {
        using var model = new OnnxEmbeddingModel(_folder, TimeProvider.System, _logger);
        using var limit = new CancellationTokenSource(TimeSpan.FromMilliseconds(50));
        var watch = Stopwatch.StartNew();

        await Should.ThrowAsync<OperationCanceledException>(async () => await model.EmbedQueryAsync("When does it end?", limit.Token));
        var vector = await model.EmbedQueryAsync("When does it end?", CancellationToken.None);

        TestContext.Out.WriteLine($"load and first question: {watch.ElapsedMilliseconds} ms, process {Environment.WorkingSet / (1024 * 1024)} MB");
        vector.Length.ShouldBe(MemoryEmbeddingLimits.Dimension);
        model.IsAvailable.ShouldBeTrue();
    }

    private static List<ReferenceVector> References() => JsonSerializer.Deserialize<List<ReferenceVector>>(
        File.ReadAllText(Path.Combine(RepositoryPaths.TestsRoot(), "Memory", "Embedding", ReferenceFile)),
        JsonSerializerOptions.Web)!;

    private static float Dot(float[] first, float[] second) => first.Zip(second, (a, b) => a * b).Sum();
}
