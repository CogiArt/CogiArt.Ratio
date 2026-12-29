// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Api.Infrastructure.Embedding;
using Microsoft.Extensions.Logging;
using Shouldly;

namespace CogiArt.Ratio.Tests.Memory.Embedding;

/// <summary>
/// The life of the model without a model file: nothing is loaded before first use, a caller that gives up does not stop the load,
/// the model is released only when idle and never during a computation, and a failed load or check is logged once.
/// </summary>
[TestFixture]
public class OnnxEmbeddingModelTests
{
    private readonly CapturingLogger<OnnxEmbeddingModel> _logger = new();
    private IdleClock _clock = null!;
    private FakeEmbeddingSession _session = null!;
    private int _loads;

    [SetUp]
    public void SetUp()
    {
        _clock = new IdleClock();
        _session = new FakeEmbeddingSession();
        _loads = 0;
        _logger.Entries.Clear();
        _logger.Messages.Clear();
    }

    [TearDown]
    public void TearDown() => _session.Dispose();

    [Test]
    public void Asking_whether_it_is_available_loads_nothing()
    {
        using var model = Model();

        model.IsAvailable.ShouldBeTrue();
        model.ModelId.ShouldBe("granite-embedding-97m-multilingual-r2:d0638e6c:fp32:384:cls:t512");
        _loads.ShouldBe(0);
    }

    [Test]
    public async Task A_caller_that_gives_up_during_the_load_does_not_stop_it()
    {
        using var release = new ManualResetEventSlim(false);
        using var loading = new ManualResetEventSlim(false);
        using var model = Model(() =>
        {
            loading.Set();
            release.Wait();
            return _session;
        });
        using var limit = new CancellationTokenSource();

        var first = model.EmbedQueryAsync("first", limit.Token);
        loading.Wait();
        await limit.CancelAsync();
        await Should.ThrowAsync<OperationCanceledException>(async () => await first);
        release.Set();

        (await model.EmbedQueryAsync("again", CancellationToken.None)).ShouldBe([5f]);
        _loads.ShouldBe(1);
    }

    [Test]
    public async Task It_is_released_after_ten_idle_minutes_and_loaded_again()
    {
        using var model = Model();
        await model.EmbedItemAsync("a", CancellationToken.None);

        _clock.Advance(EmbeddingModelPins.IdleUnload - TimeSpan.FromSeconds(1));
        model.IsLoaded.ShouldBeTrue();
        _clock.Advance(TimeSpan.FromSeconds(1));
        model.IsLoaded.ShouldBeFalse();
        _session.Disposed.ShouldBeTrue();

        await model.EmbedItemAsync("a", CancellationToken.None);
        _loads.ShouldBe(2);
    }

    [Test]
    public async Task Every_load_writes_its_duration_and_no_text()
    {
        using var model = Model(() =>
        {
            _clock.Advance(TimeSpan.FromMilliseconds(1234));
            return _session;
        });

        await model.EmbedQueryAsync("owner words", CancellationToken.None);
        await model.EmbedQueryAsync("owner words", CancellationToken.None);
        _clock.Advance(EmbeddingModelPins.IdleUnload);
        await model.EmbedQueryAsync("owner words", CancellationToken.None);

        _logger.Messages.Where(entry => entry.Level == LogLevel.Information).Select(entry => entry.Message)
            .ShouldBe(["The embedding model loaded in 1234 ms.", "The embedding model loaded in 1234 ms."]);
        _logger.Messages.ShouldAllBe(entry => !entry.Message.Contains("owner words"));
    }

    [Test]
    public async Task It_is_never_released_during_a_computation()
    {
        using var model = Model();
        await model.EmbedItemAsync("a", CancellationToken.None);
        _session.Running.Reset();
        _session.Finish.Reset();
        using var limit = new CancellationTokenSource();
        var running = model.EmbedQueryAsync("b", limit.Token);
        _session.Running.Wait();
        await limit.CancelAsync();
        await Should.ThrowAsync<OperationCanceledException>(async () => await running);

        _clock.Advance(EmbeddingModelPins.IdleUnload * 2);
        model.UnloadIfIdle();

        _session.Disposed.ShouldBeFalse();
        _session.Finish.Set();
        await model.EmbedItemAsync("c", CancellationToken.None);
        _session.DisposedWhileRunning.ShouldBeFalse();
    }

    [Test]
    public async Task Overlapping_callers_compute_one_at_a_time()
    {
        using var model = Model();
        _session.Finish.Reset();

        var first = model.EmbedQueryAsync("a", CancellationToken.None);
        _session.Running.Wait();
        var second = model.EmbedItemAsync("bb", CancellationToken.None);
        await Task.Delay(TimeSpan.FromMilliseconds(200));
        _session.Calls.ShouldBe(1);
        _session.Finish.Set();

        (await first).ShouldBe([1f]);
        (await second).ShouldBe([2f]);
        _session.MostAtOnce.ShouldBe(1);
        _loads.ShouldBe(1);
    }

    [Test]
    public async Task A_failed_load_makes_it_unavailable_and_is_logged_once()
    {
        using var model = Model(() => throw new DllNotFoundException("native library"));

        await Should.ThrowAsync<DllNotFoundException>(async () => await model.EmbedQueryAsync("a", CancellationToken.None));
        await Should.ThrowAsync<InvalidOperationException>(async () => await model.EmbedQueryAsync("b", CancellationToken.None));

        model.IsAvailable.ShouldBeFalse();
        _loads.ShouldBe(1);
        _logger.Entries.Count(entry => entry.Level == LogLevel.Warning).ShouldBe(1);
    }

    [Test]
    public async Task Files_that_cannot_be_used_load_nothing_and_are_logged_once()
    {
        using var model = new OnnxEmbeddingModel(() => "the model folder does not exist", Load(() => _session), _clock, _logger);

        model.IsAvailable.ShouldBeFalse();
        await Should.ThrowAsync<InvalidOperationException>(async () => await model.EmbedQueryAsync("a", CancellationToken.None));
        _loads.ShouldBe(0);
        _logger.Entries.Count.ShouldBe(1);
    }

    [Test]
    public async Task A_question_keeps_the_end_and_a_stored_entry_the_start_of_a_long_text()
    {
        using var model = Model();

        await model.EmbedQueryAsync("a", CancellationToken.None);
        await model.EmbedItemAsync("a", CancellationToken.None);

        _session.Cuts.ShouldBe([EmbeddingCut.KeepEnd, EmbeddingCut.KeepStart]);
    }

    [Test]
    public async Task Files_that_no_longer_pass_at_a_reload_make_it_unavailable_and_are_logged_once()
    {
        string? problem = null;
        using var model = new OnnxEmbeddingModel(() => problem, Load(() => _session), _clock, _logger);
        await model.EmbedItemAsync("a", CancellationToken.None);
        _clock.Advance(EmbeddingModelPins.IdleUnload);
        problem = "the file onnx/model.onnx does not have the pinned SHA-256";

        await Should.ThrowAsync<InvalidOperationException>(async () => await model.EmbedQueryAsync("b", CancellationToken.None));
        await Should.ThrowAsync<InvalidOperationException>(async () => await model.EmbedQueryAsync("c", CancellationToken.None));

        model.IsAvailable.ShouldBeFalse();
        _loads.ShouldBe(1);
        _logger.Entries.Count(entry => entry.Level == LogLevel.Warning).ShouldBe(1);
    }

    [Test]
    public async Task A_release_that_throws_does_not_reach_the_timer()
    {
        using var model = Model();
        await model.EmbedItemAsync("a", CancellationToken.None);
        _session.DisposeFails = true;

        Should.NotThrow(() => _clock.Advance(EmbeddingModelPins.IdleUnload));

        model.IsLoaded.ShouldBeFalse();
        _logger.Entries.Count(entry => entry.Level == LogLevel.Warning).ShouldBe(1);
        _session.DisposeFails = false;
    }

    [Test]
    public async Task Disposing_during_a_computation_waits_for_it_before_the_release()
    {
        var model = Model();
        _session.Finish.Reset();
        var running = model.EmbedQueryAsync("ab", CancellationToken.None);
        _session.Running.Wait();

        var disposing = Task.Run(model.Dispose);
        await Task.Delay(TimeSpan.FromMilliseconds(200));
        disposing.IsCompleted.ShouldBeFalse();
        _session.Disposed.ShouldBeFalse();
        _session.Finish.Set();

        (await running).ShouldBe([2f]);
        await disposing;
        _session.Disposed.ShouldBeTrue();
        _session.DisposedWhileRunning.ShouldBeFalse();
    }

    private OnnxEmbeddingModel Model(Func<IEmbeddingSession>? load = null) =>
        new(check: () => null, Load(load ?? (() => _session)), _clock, _logger);

    private Func<IEmbeddingSession> Load(Func<IEmbeddingSession> load) => () =>
    {
        _loads++;
        return load();
    };
}
