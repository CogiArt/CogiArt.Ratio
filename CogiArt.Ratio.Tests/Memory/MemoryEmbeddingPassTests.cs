// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.Memory;
using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Api.Infrastructure.Embedding;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;

namespace CogiArt.Ratio.Tests.Memory;

/// <summary>
/// The background job and the search without a database: missing, outdated and foreign-model vectors are computed, a failure is
/// repeated, and without a model or without the vector tables nothing is computed or searched.
/// </summary>
[TestFixture]
public class MemoryEmbeddingPassTests
{
    private readonly FakeMemoryVectorStore _store = new();
    private readonly FakeEmbeddingModel _model = new();
    private MemoryEmbeddingFailures _failures = null!;

    [SetUp]
    public void SetUp()
    {
        _failures = new MemoryEmbeddingFailures();
        _store.Sources.Clear();
        _model.FailuresLeft = 0;
        _model.AlwaysFailsOn = null;
        _model.ModelId = "fake-a";
        _model.IsAvailable = true;
        _model.UnavailableAfterFailure = false;
        _model.Embedded.Clear();
    }

    [Test]
    public async Task Text_and_original_quote_are_embedded_together_and_only_once()
    {
        _store.Sources.Add(Source("Invoices go out on Friday.", "Rechnungen gehen freitags raus."));

        await Pass().RunAsync(CancellationToken.None);
        await Pass().RunAsync(CancellationToken.None);

        _model.Embedded.ShouldBe(["Invoices go out on Friday.\nRechnungen gehen freitags raus."]);
    }

    [Test]
    public async Task A_changed_text_and_another_model_are_computed_again()
    {
        _store.Sources.Add(Source("Keep it short.", "Kurz halten."));
        await Pass().RunAsync(CancellationToken.None);

        _store.Sources[0] = _store.Sources[0] with { Text = "Keep it very short." };
        await Pass().RunAsync(CancellationToken.None);
        _model.ModelId = "fake-b";
        await Pass().RunAsync(CancellationToken.None);

        _model.Embedded.Count.ShouldBe(3);
        _store.Sources[0].StoredModelId.ShouldBe("fake-b");
    }

    [Test]
    public async Task A_failed_item_is_counted_the_others_go_on_and_the_next_run_repeats_it()
    {
        _store.Sources.Add(Source("First.", "Erstens."));
        _store.Sources.Add(Source("Second.", "Zweitens."));
        _model.FailuresLeft = 1;

        var first = await Pass().RunAsync(CancellationToken.None);
        var second = await Pass().RunAsync(CancellationToken.None);

        first.ShouldBe(new MemoryEmbeddingPassResult(Saved: 1, Failed: 1, More: false));
        second.ShouldBe(new MemoryEmbeddingPassResult(Saved: 1, Failed: 0, More: false));
    }

    [Test]
    public async Task One_run_computes_at_most_one_batch()
    {
        for (var index = 0; index <= MemoryEmbeddingLimits.BatchSize; index++)
        {
            _store.Sources.Add(Source($"Item {index}.", "Quote."));
        }

        var result = await Pass().RunAsync(CancellationToken.None);

        result.ShouldBe(new MemoryEmbeddingPassResult(MemoryEmbeddingLimits.BatchSize, 0, More: true));
    }

    [Test]
    public async Task Items_that_always_fail_never_keep_the_others_from_their_turn()
    {
        for (var index = 0; index < MemoryEmbeddingLimits.BatchSize; index++)
        {
            _store.Sources.Add(Source($"BROKEN {index}.", "Quote."));
        }

        _store.Sources.Add(Source("Sound.", "Quote."));
        _model.AlwaysFailsOn = "BROKEN";

        await Pass().RunAsync(CancellationToken.None);
        await Pass().RunAsync(CancellationToken.None);

        _store.Sources[^1].StoredModelId.ShouldBe("fake-a");
    }

    [Test]
    public async Task A_run_stops_once_the_model_is_unavailable()
    {
        _store.Sources.Add(Source("First.", "Erstens."));
        _store.Sources.Add(Source("Second.", "Zweitens."));
        _model.FailuresLeft = 1;
        _model.UnavailableAfterFailure = true;

        var result = await Pass().RunAsync(CancellationToken.None);

        result.ShouldBe(new MemoryEmbeddingPassResult(Saved: 0, Failed: 1, More: false));
        _model.Embedded.ShouldBeEmpty();
    }

    [Test]
    public async Task The_worker_ends_once_the_model_is_unavailable()
    {
        _store.Sources.Add(Source("Keep it short.", "Kurz halten."));
        _model.FailuresLeft = 1;
        _model.UnavailableAfterFailure = true;
        using var worker = Worker(MemoryVectorState.Ready, _model, new ImmediateTimeProvider());

        await worker.StartAsync(CancellationToken.None);
        await worker.ExecuteTask!.WaitAsync(TimeSpan.FromSeconds(10));

        _store.Sources[0].StoredModelId.ShouldBeNull();
    }

    [Test]
    public async Task The_worker_repeats_after_a_failure()
    {
        _store.Sources.Add(Source("Keep it short.", "Kurz halten."));
        _model.FailuresLeft = 2;
        var clock = new ImmediateTimeProvider();
        using var worker = Worker(MemoryVectorState.Ready, _model, clock);

        await worker.StartAsync(CancellationToken.None);
        for (var wait = 0; wait < 500 && _store.Sources[0].StoredModelId is null; wait++)
        {
            await Task.Delay(10);
        }

        await worker.StopAsync(CancellationToken.None);

        _store.Sources[0].StoredModelId.ShouldBe("fake-a");
        clock.Asked.ShouldContain(MemoryEmbeddingLimits.RetryDelay);
    }

    [TestCase(MemoryVectorState.ExtensionNotInstalled)]
    [TestCase(MemoryVectorState.ExtensionNotEnabled)]
    [TestCase(MemoryVectorState.MigrationFailed)]
    public async Task Without_the_vector_tables_nothing_is_computed_or_searched(MemoryVectorState state)
    {
        _store.Sources.Add(Source("Keep it short.", "Kurz halten."));
        using var worker = Worker(state, _model, new ImmediateTimeProvider());

        await worker.StartAsync(CancellationToken.None);
        await worker.ExecuteTask!;
        var hits = await Search(state, _model).FindAsync(1, "short", CancellationToken.None);

        hits.ShouldBeEmpty();
        _store.Searches.ShouldBe(0);
        _model.Embedded.ShouldBeEmpty();
    }

    [Test]
    public async Task Without_a_model_nothing_is_computed_or_searched()
    {
        _store.Sources.Add(Source("Keep it short.", "Kurz halten."));
        var none = new NoEmbeddingModel();
        using var worker = Worker(MemoryVectorState.Ready, none, new ImmediateTimeProvider());

        await worker.StartAsync(CancellationToken.None);
        await worker.ExecuteTask!;
        var hits = await Search(MemoryVectorState.Ready, none).FindAsync(1, "short", CancellationToken.None);

        hits.ShouldBeEmpty();
        _store.Searches.ShouldBe(0);
        _store.Sources[0].StoredModelId.ShouldBeNull();
    }

    private static MemoryEmbeddingSource Source(string text, string quote) => new(Guid.NewGuid(), text, quote, null, null);

    private MemoryEmbeddingPass Pass() => new(_store, _model, _failures, NullLogger<MemoryEmbeddingPass>.Instance);

    private MemoryVectorSearch Search(MemoryVectorState state, IEmbeddingModel model) => new(_store, model, Status(state), new MemoryQueryGate());

    private MemoryEmbeddingWorker Worker(MemoryVectorState state, IEmbeddingModel model, TimeProvider clock)
    {
        var services = new ServiceCollection()
            .AddScoped(_ => new MemoryEmbeddingPass(_store, model, _failures, NullLogger<MemoryEmbeddingPass>.Instance))
            .BuildServiceProvider();
        return new MemoryEmbeddingWorker(
            services.GetRequiredService<IServiceScopeFactory>(), Status(state), model, clock, NullLogger<MemoryEmbeddingWorker>.Instance);
    }

    private static MemoryVectorStatus Status(MemoryVectorState state)
    {
        var status = new MemoryVectorStatus();
        status.Set(state, null);
        return status;
    }
}
