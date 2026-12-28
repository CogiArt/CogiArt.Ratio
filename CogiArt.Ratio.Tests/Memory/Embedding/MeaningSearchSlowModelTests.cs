// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using CogiArt.Ratio.Api.Application.Memory;
using CogiArt.Ratio.Api.Infrastructure.Embedding;
using Shouldly;

namespace CogiArt.Ratio.Tests.Memory.Embedding;

/// <summary>
/// The meaning search over the real model class with a slow session: a question that is given up keeps the one-question gate until
/// the computation has really ended, so the next question gets no hit at once instead of waiting for the model.
/// </summary>
[TestFixture]
public class MeaningSearchSlowModelTests
{
    private const int Owner = 1;
    private const string Question = "When do invoices go out?";
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

    [Test]
    public async Task A_question_given_up_during_the_load_keeps_the_others_away_until_it_has_ended()
    {
        using var session = new FakeEmbeddingSession();
        using var loading = new ManualResetEventSlim(false);
        using var loaded = new ManualResetEventSlim(false);
        var loads = 0;
        using var model = new OnnxEmbeddingModel(
            check: () => null,
            () =>
            {
                loads++;
                loading.Set();
                loaded.Wait();
                return session;
            },
            new IdleClock(),
            new CapturingLogger<OnnxEmbeddingModel>());
        var store = new FakeMemoryVectorStore();
        store.Hits.Add(new MemoryVectorHit(Guid.NewGuid(), 0.9));
        var status = new MemoryVectorStatus();
        status.Set(MemoryVectorState.Ready, null);
        var search = new MemoryVectorSearch(store, model, status, new MemoryQueryGate());
        using var limit = new CancellationTokenSource();

        var first = search.FindAsync(Owner, Question, limit.Token);
        loading.Wait(Patience).ShouldBeTrue();
        await limit.CancelAsync();
        await Should.ThrowAsync<OperationCanceledException>(async () => await first);

        (await search.FindAsync(Owner, Question, CancellationToken.None).WaitAsync(Patience)).ShouldBeEmpty();
        session.Calls.ShouldBe(0);
        store.Searches.ShouldBe(0);
        loaded.Set();

        var watch = Stopwatch.StartNew();
        var third = await search.FindAsync(Owner, Question, CancellationToken.None).WaitAsync(Patience);
        while (third.Count == 0 && watch.Elapsed < Patience)
        {
            await Task.Delay(20);
            third = await search.FindAsync(Owner, Question, CancellationToken.None).WaitAsync(Patience);
        }

        third.ShouldBe(store.Hits);
        loads.ShouldBe(1);
        session.Calls.ShouldBe(2);
    }
}
