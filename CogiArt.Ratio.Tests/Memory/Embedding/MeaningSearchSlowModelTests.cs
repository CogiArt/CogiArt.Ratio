// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using CogiArt.Ratio.Api.Application.Memory;
using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Infrastructure.Embedding;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;

namespace CogiArt.Ratio.Tests.Memory.Embedding;

/// <summary>
/// The meaning search over the real model class with a slow session: a question that is given up keeps the one-question gate until
/// the computation has really ended, so the next question gets no hit at once instead of waiting for the model. The two searches of
/// a run follow each other: the second never finds the gate taken by the first.
/// </summary>
[TestFixture]
public class MeaningSearchSlowModelTests
{
    private const int Owner = 1;
    private const int Runs = 20;
    private const string Question = "When do invoices go out?";
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);
    private static readonly IReadOnlyList<IReadOnlyList<MessageSegment>> FollowUp =
        [[new MessageSegment(MessageSegmentKind.Speech, "About the invoices.")], [new MessageSegment(MessageSegmentKind.Speech, "And now?")]];

    [Test]
    public async Task The_second_search_of_a_run_is_not_kept_away_by_the_first()
    {
        using var session = new FakeEmbeddingSession();
        using var model = Model(session);
        var store = Store();
        var recall = new MemoryMeaningRecall(
            Search(store, model), Sentences(TimeProvider.System), TimeProvider.System, NullLogger<MemoryMeaningRecall>.Instance);

        for (var run = 0; run < Runs; run++)
        {
            var (first, second, _) = await recall.FindAsync(Owner, FollowUp, [], [], null, CancellationToken.None).WaitAsync(Patience);

            first.ShouldBe(store.Hits);
            second.ShouldBe(store.Hits);
        }

        session.Calls.ShouldBe(2 * Runs);
        session.MostAtOnce.ShouldBe(1);
    }

    [Test]
    public async Task A_second_search_given_up_at_the_limit_keeps_the_gate_until_its_computation_has_ended()
    {
        using var session = new FakeEmbeddingSession();
        using var model = Model(session);
        var store = Store();
        store.Searched = () =>
        {
            session.Running.Reset();
            session.Finish.Reset();
        };
        var clock = new FiredOnDemandTimeProvider();
        var search = Search(store, model);
        var recall = new MemoryMeaningRecall(search, Sentences(clock), clock, NullLogger<MemoryMeaningRecall>.Instance);

        var running = recall.FindAsync(Owner, FollowUp, [], [], null, CancellationToken.None);
        SpinWait.SpinUntil(() => session.Calls == 2, Patience).ShouldBeTrue();
        clock.Fire();
        var (first, second, _) = await running.WaitAsync(Patience);
        store.Searched = null;

        first.ShouldBe(store.Hits);
        second.ShouldBeEmpty();
        (await search.FindAsync(Owner, Question, CancellationToken.None).WaitAsync(Patience)).ShouldBeEmpty();
        session.Calls.ShouldBe(2);
        session.Finish.Set();

        (await UntilFree(search)).ShouldBe(store.Hits);
        session.Calls.ShouldBe(3);
    }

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
        var store = Store();
        var search = Search(store, model);
        using var limit = new CancellationTokenSource();

        var first = search.FindAsync(Owner, Question, limit.Token);
        loading.Wait(Patience).ShouldBeTrue();
        await limit.CancelAsync();
        await Should.ThrowAsync<OperationCanceledException>(async () => await first);

        (await search.FindAsync(Owner, Question, CancellationToken.None).WaitAsync(Patience)).ShouldBeEmpty();
        session.Calls.ShouldBe(0);
        store.Searches.ShouldBe(0);
        loaded.Set();

        (await UntilFree(search)).ShouldBe(store.Hits);
        loads.ShouldBe(1);
        session.Calls.ShouldBe(2);
    }

    private static MemorySearchSentence Sentences(TimeProvider clock) =>
        new(new MemorySearchSentencePause(clock), clock, NullLogger<MemorySearchSentence>.Instance);

    private static OnnxEmbeddingModel Model(FakeEmbeddingSession session) =>
        new(check: () => null, () => session, new IdleClock(), new CapturingLogger<OnnxEmbeddingModel>());

    private static FakeMemoryVectorStore Store()
    {
        var store = new FakeMemoryVectorStore();
        store.Hits.Add(new MemoryVectorHit(Guid.NewGuid(), 0.9));
        return store;
    }

    private static MemoryVectorSearch Search(FakeMemoryVectorStore store, OnnxEmbeddingModel model)
    {
        var status = new MemoryVectorStatus();
        status.Set(MemoryVectorState.Ready, null);
        return new MemoryVectorSearch(store, model, status, new MemoryQueryGate());
    }

    private static async Task<IReadOnlyList<MemoryVectorHit>> UntilFree(MemoryVectorSearch search)
    {
        var watch = Stopwatch.StartNew();
        var hits = await search.FindAsync(Owner, Question, CancellationToken.None).WaitAsync(Patience);
        while (hits.Count == 0 && watch.Elapsed < Patience)
        {
            await Task.Delay(20);
            hits = await search.FindAsync(Owner, Question, CancellationToken.None).WaitAsync(Patience);
        }

        return hits;
    }
}
