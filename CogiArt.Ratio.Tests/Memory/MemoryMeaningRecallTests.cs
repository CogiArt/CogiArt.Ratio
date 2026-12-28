// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.Memory;
using CogiArt.Ratio.Api.Application.Orchestration;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;

namespace CogiArt.Ratio.Tests.Memory;

/// <summary>
/// The recall before a run never holds the answer up: a failing or a silent search gives no hit, and a second search that fails,
/// is too slow or finds the embedding busy leaves the hits of the first one.
/// </summary>
[TestFixture]
public class MemoryMeaningRecallTests
{
    private static readonly IReadOnlyList<IReadOnlyList<MessageSegment>> Messages =
        [[new MessageSegment(MessageSegmentKind.Speech, "When do invoices go out?")]];

    private static readonly IReadOnlyList<IReadOnlyList<MessageSegment>> FollowUp =
        [[new MessageSegment(MessageSegmentKind.Speech, "About the invoices.")], [new MessageSegment(MessageSegmentKind.Speech, "And now?")]];

    [Test]
    public async Task A_hit_of_the_search_is_handed_on()
    {
        var store = new FakeMemoryVectorStore();
        store.Hits.Add(new MemoryVectorHit(Guid.NewGuid(), 0.9));

        var (first, second) = await Recall(store, new FixedVectorModel(), TimeProvider.System).FindAsync(1, Messages, CancellationToken.None);

        first.ShouldBe(store.Hits);
        second.ShouldBeEmpty();
        store.Searches.ShouldBe(1);
    }

    [Test]
    public async Task With_a_previous_message_it_searches_twice_newest_alone_first()
    {
        var store = TwoSearches();
        var model = new FixedVectorModel();

        var (first, second) = await Recall(store, model, TimeProvider.System).FindAsync(1, FollowUp, CancellationToken.None);

        model.Queries.ShouldBe(["And now?", "About the invoices. And now?"]);
        first.ShouldBe(store.HitsPerSearch[0]);
        second.ShouldBe(store.HitsPerSearch[1]);
    }

    [Test]
    public async Task A_failing_second_search_leaves_the_first()
    {
        var store = TwoSearches();

        var (first, second) = await Recall(store, new FixedVectorModel { FailsFromQuery = 2 }, TimeProvider.System)
            .FindAsync(1, FollowUp, CancellationToken.None);

        first.ShouldBe(store.HitsPerSearch[0]);
        second.ShouldBeEmpty();
    }

    [Test]
    public async Task A_second_search_over_the_time_limit_leaves_the_first()
    {
        var store = TwoSearches();
        var clock = new FiredOnDemandTimeProvider();
        var model = new FixedVectorModel { HangsFromQuery = 2, Hanging = clock.Fire };

        var (first, second) = await Recall(store, model, clock).FindAsync(1, FollowUp, CancellationToken.None)
            .WaitAsync(TimeSpan.FromSeconds(10));

        first.ShouldBe(store.HitsPerSearch[0]);
        second.ShouldBeEmpty();
        model.Queries.Count.ShouldBe(2);
        clock.Timers.ShouldBe(1);
    }

    [Test]
    public async Task A_busy_embedding_before_the_second_search_leaves_the_first()
    {
        var store = TwoSearches();
        var gate = new MemoryQueryGate();
        store.Searched = () => gate.TryEnter();
        var model = new FixedVectorModel();

        var (first, second) = await Recall(store, model, TimeProvider.System, gate).FindAsync(1, FollowUp, CancellationToken.None);

        first.ShouldBe(store.HitsPerSearch[0]);
        second.ShouldBeEmpty();
        model.Queries.Count.ShouldBe(1);
    }

    [Test]
    public async Task After_a_failed_first_search_no_second_one_is_started()
    {
        var model = new FixedVectorModel { Fails = true };

        var (first, second) = await Recall(TwoSearches(), model, TimeProvider.System).FindAsync(1, FollowUp, CancellationToken.None);

        first.ShouldBeEmpty();
        second.ShouldBeEmpty();
        model.Queries.Count.ShouldBe(1);
    }

    [Test]
    public async Task The_run_cancelled_during_the_second_search_is_not_turned_into_a_result()
    {
        using var cancelled = new CancellationTokenSource();
        var model = new FixedVectorModel { HangsFromQuery = 2, Hanging = cancelled.Cancel };

        await Should.ThrowAsync<OperationCanceledException>(() =>
            Recall(TwoSearches(), model, TimeProvider.System).FindAsync(1, FollowUp, cancelled.Token).WaitAsync(TimeSpan.FromSeconds(10)));
    }

    [Test]
    public async Task A_failing_model_gives_no_hit() =>
        (await Recall(new FakeMemoryVectorStore(), new FixedVectorModel { Fails = true }, TimeProvider.System)
            .FindAsync(1, Messages, CancellationToken.None)).First.ShouldBeEmpty();

    [Test]
    public async Task A_silent_model_is_given_up_after_the_time_limit()
    {
        var clock = new ImmediateTimeProvider();

        var hits = await Recall(new FakeMemoryVectorStore(), new FixedVectorModel { Hangs = true }, clock)
            .FindAsync(1, Messages, CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(10));

        hits.First.ShouldBeEmpty();
    }

    [Test]
    public async Task While_a_given_up_computation_still_runs_no_second_one_is_started()
    {
        var model = new FixedVectorModel { Hangs = true };
        var recall = Recall(new FakeMemoryVectorStore(), model, new ImmediateTimeProvider());

        await recall.FindAsync(1, Messages, CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(10));
        var second = await recall.FindAsync(1, Messages, CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(10));

        second.First.ShouldBeEmpty();
        model.Queries.Count.ShouldBe(1);
    }

    [Test]
    public async Task The_cancelled_run_is_not_turned_into_no_hit()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Should.ThrowAsync<OperationCanceledException>(() =>
            Recall(new FakeMemoryVectorStore(), new FixedVectorModel(), TimeProvider.System).FindAsync(1, Messages, cancelled.Token));
    }

    private static FakeMemoryVectorStore TwoSearches()
    {
        var store = new FakeMemoryVectorStore();
        store.HitsPerSearch.Add([new MemoryVectorHit(Guid.NewGuid(), 0.9)]);
        store.HitsPerSearch.Add([new MemoryVectorHit(Guid.NewGuid(), 0.8)]);
        return store;
    }

    private static MemoryMeaningRecall Recall(
        FakeMemoryVectorStore store, FixedVectorModel model, TimeProvider clock, MemoryQueryGate? gate = null)
    {
        var status = new MemoryVectorStatus();
        status.Set(MemoryVectorState.Ready, null);
        return new MemoryMeaningRecall(new MemoryVectorSearch(store, model, status, gate ?? new MemoryQueryGate()), clock, NullLogger<MemoryMeaningRecall>.Instance);
    }
}
