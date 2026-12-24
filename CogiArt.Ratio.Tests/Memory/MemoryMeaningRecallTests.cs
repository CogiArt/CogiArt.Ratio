// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.Memory;
using CogiArt.Ratio.Api.Application.Orchestration;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;

namespace CogiArt.Ratio.Tests.Memory;

/// <summary>
/// The recall before a run never holds the answer up: a failing or a silent search gives no hit.
/// </summary>
[TestFixture]
public class MemoryMeaningRecallTests
{
    private static readonly IReadOnlyList<IReadOnlyList<MessageSegment>> Messages =
        [[new MessageSegment(MessageSegmentKind.Speech, "When do invoices go out?")]];

    [Test]
    public async Task A_hit_of_the_search_is_handed_on()
    {
        var store = new FakeMemoryVectorStore();
        store.Hits.Add(new MemoryVectorHit(Guid.NewGuid(), 0.9));

        (await Recall(store, new FixedVectorModel(), TimeProvider.System).FindAsync(1, Messages, CancellationToken.None))
            .ShouldBe(store.Hits);
    }

    [Test]
    public async Task A_failing_model_gives_no_hit() =>
        (await Recall(new FakeMemoryVectorStore(), new FixedVectorModel { Fails = true }, TimeProvider.System)
            .FindAsync(1, Messages, CancellationToken.None)).ShouldBeEmpty();

    [Test]
    public async Task A_silent_model_is_given_up_after_the_time_limit()
    {
        var clock = new ImmediateTimeProvider();

        var hits = await Recall(new FakeMemoryVectorStore(), new FixedVectorModel { Hangs = true }, clock)
            .FindAsync(1, Messages, CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(10));

        hits.ShouldBeEmpty();
    }

    [Test]
    public async Task While_a_given_up_computation_still_runs_no_second_one_is_started()
    {
        var model = new FixedVectorModel { Hangs = true };
        var recall = Recall(new FakeMemoryVectorStore(), model, new ImmediateTimeProvider());

        await recall.FindAsync(1, Messages, CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(10));
        var second = await recall.FindAsync(1, Messages, CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(10));

        second.ShouldBeEmpty();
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

    private static MemoryMeaningRecall Recall(FakeMemoryVectorStore store, FixedVectorModel model, TimeProvider clock)
    {
        var status = new MemoryVectorStatus();
        status.Set(MemoryVectorState.Ready, null);
        return new MemoryMeaningRecall(new MemoryVectorSearch(store, model, status, new MemoryQueryGate()), clock, NullLogger<MemoryMeaningRecall>.Instance);
    }
}
