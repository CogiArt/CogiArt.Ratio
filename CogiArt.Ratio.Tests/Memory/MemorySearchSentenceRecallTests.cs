// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Llm.Providers;
using CogiArt.Ratio.Api.Application.Memory;
using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Api.Domain.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;

namespace CogiArt.Ratio.Tests.Memory;

/// <summary>
/// The search sentence inside the recall: it replaces the second question only, its time is not the search's time, and without a
/// sentence the second search asks as before.
/// </summary>
[TestFixture]
public class MemorySearchSentenceRecallTests
{
    private const string Newest = "And there?";
    private const string WithPrevious = "About the Spitex. And there?";
    private static readonly TimeSpan SearchTakes = TimeSpan.FromMilliseconds(500);

    private static readonly IReadOnlyList<IReadOnlyList<MessageSegment>> FollowUp =
        [[new MessageSegment(MessageSegmentKind.Speech, "About the Spitex.")], [new MessageSegment(MessageSegmentKind.Speech, Newest)]];

    private ManualTimerClock _clock = null!;
    private SentenceModel _llm = null!;
    private FakeMemoryVectorStore _store = null!;
    private FixedVectorModel _embedding = null!;
    private IReadOnlyList<MemoryItem> _items = [];

    [SetUp]
    public void SetUp()
    {
        _clock = new ManualTimerClock();
        _llm = new SentenceModel();
        _embedding = new FixedVectorModel();
        _store = new FakeMemoryVectorStore();
        _items = SentenceItems.Of(MemoryLimits.SendAllMaxItems + 1);
        _store.HitsPerSearch.Add(Hits(_items, 0.9));
        _store.HitsPerSearch.Add(Hits(_items, 0.8));
    }

    [Test]
    public async Task The_sentence_replaces_the_second_question_only()
    {
        var (first, second, used) = await FindAsync();

        _embedding.Queries.ShouldBe([Newest, SentenceModel.Sentence]);
        first.ShouldBe(_store.HitsPerSearch[0]);
        second.ShouldBe(_store.HitsPerSearch[1]);
        used.ShouldBeTrue();
    }

    [Test]
    public async Task A_slow_sentence_does_not_eat_the_time_of_the_second_search()
    {
        _store.Searched = () => _clock.Advance(SearchTakes);
        _llm.Answer = _ =>
        {
            _clock.Advance(TimeSpan.FromMilliseconds(1_900));
            return Task.FromResult(SentenceModel.Says(SentenceModel.Sentence));
        };

        var (_, second, used) = await FindAsync();

        _embedding.Queries.ShouldBe([Newest, SentenceModel.Sentence]);
        second.ShouldBe(_store.HitsPerSearch[1]);
        used.ShouldBeTrue();
    }

    [Test]
    public async Task The_second_search_keeps_only_the_search_time_the_first_left()
    {
        _store.Searched = () => _clock.Advance(SearchTakes);
        _llm.Answer = _ =>
        {
            _clock.Advance(TimeSpan.FromMilliseconds(1_900));
            return Task.FromResult(SentenceModel.Says(SentenceModel.Sentence));
        };
        _embedding.HangsFromQuery = 2;
        _embedding.Hanging = () => _clock.Advance(MemoryMeaningLimits.SearchTimeout - SearchTakes);

        var (first, second, used) = await FindAsync();

        first.ShouldNotBeEmpty();
        second.ShouldBeEmpty();
        used.ShouldBeFalse();
    }

    [TestCase("timeout")]
    [TestCase("error")]
    [TestCase("discarded")]
    public async Task Without_a_sentence_the_second_search_asks_as_before(string cause)
    {
        _store.Searched = () => _clock.Advance(SearchTakes);
        _llm.Answer = async token =>
        {
            switch (cause)
            {
                case "timeout":
                    _clock.Advance(MemoryMeaningLimits.SentenceTimeout);
                    await Task.Delay(Timeout.InfiniteTimeSpan, token);
                    return SentenceModel.Says("never");
                case "error":
                    throw new HttpRequestException("down");
                default:
                    return SentenceModel.Says("two\nlines");
            }
        };

        var (_, second, used) = await FindAsync();

        _embedding.Queries.ShouldBe([Newest, WithPrevious]);
        second.ShouldBe(_store.HitsPerSearch[1]);
        used.ShouldBeFalse();
    }

    [Test]
    public async Task Without_hits_of_the_first_search_there_is_no_call()
    {
        _store.HitsPerSearch[0] = [];

        var (_, _, used) = await FindAsync();

        _llm.Requests.ShouldBeEmpty();
        _embedding.Queries.ShouldBe([Newest]);
        used.ShouldBeFalse();
    }

    [Test]
    public async Task No_call_when_more_than_the_offer_lack_a_vector()
    {
        _items = SentenceItems.Of(30);
        _store.HitsPerSearch[0] = Hits([.. _items.Take(15)], 0.9);

        var (_, _, used) = await FindAsync();

        _llm.Requests.ShouldBeEmpty();
        _embedding.Queries.ShouldBe([Newest, WithPrevious]);
        used.ShouldBeFalse();
    }

    [Test]
    public async Task No_call_when_only_items_that_are_never_offered_have_vectors()
    {
        _items = SentenceItems.Of(MemoryMeaningLimits.OfferMaxItems + 1, rules: 15);
        _store.HitsPerSearch[0] = Hits([.. _items.Where(item => item.Kind == MemoryKind.Rule)], 0.9);

        await FindAsync();

        _llm.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task With_as_many_missing_vectors_as_the_offer_holds_the_call_is_made()
    {
        _items = SentenceItems.Of(30);
        _store.HitsPerSearch[0] = Hits([.. _items.Skip(MemoryMeaningLimits.OfferMaxItems)], 0.9);
        _store.HitsPerSearch[1] = Hits([.. _items.Skip(MemoryMeaningLimits.OfferMaxItems)], 0.8);

        var (_, _, used) = await FindAsync();

        _llm.Requests.Count.ShouldBe(1);
        used.ShouldBeTrue();
    }

    [Test]
    public async Task A_second_search_that_hits_nothing_offerable_does_not_count_as_used()
    {
        _store.HitsPerSearch[1] = [new MemoryVectorHit(Guid.NewGuid(), 0.8)];

        var (_, _, used) = await FindAsync();

        _llm.Requests.Count.ShouldBe(1);
        used.ShouldBeFalse();
    }

    [Test]
    public async Task A_sentence_is_searched_although_the_previous_message_is_pasted()
    {
        IReadOnlyList<IReadOnlyList<MessageSegment>> messages =
            [FollowUp[0], [new MessageSegment(MessageSegmentKind.Pasted, "FOREIGN")], FollowUp[1]];

        var (_, second, used) = await FindAsync(messages: messages);

        _embedding.Queries.ShouldBe([Newest, SentenceModel.Sentence]);
        second.ShouldNotBeEmpty();
        used.ShouldBeTrue();
    }

    [Test]
    public async Task The_cancelled_run_gets_through_the_call()
    {
        using var run = new CancellationTokenSource();
        _llm.Answer = async token =>
        {
            await run.CancelAsync();
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
            return SentenceModel.Says("never");
        };

        await Should.ThrowAsync<OperationCanceledException>(() => FindAsync(cancellationToken: run.Token));
        _embedding.Queries.Count.ShouldBe(1);
    }

    private async Task<(IReadOnlyList<MemoryVectorHit> First, IReadOnlyList<MemoryVectorHit> Second, bool Used)> FindAsync(
        IReadOnlyList<IReadOnlyList<MessageSegment>>? messages = null, CancellationToken cancellationToken = default)
    {
        var status = new MemoryVectorStatus();
        status.Set(MemoryVectorState.Ready, null);
        var recall = new MemoryMeaningRecall(
            new MemoryVectorSearch(_store, _embedding, status, new MemoryQueryGate()),
            new MemorySearchSentence(new MemorySearchSentencePause(_clock), _clock, NullLogger<MemorySearchSentence>.Instance),
            _clock, NullLogger<MemoryMeaningRecall>.Instance);
        return await recall.FindAsync(
                1, messages ?? FollowUp, _items, messages ?? FollowUp, _llm.Configured, cancellationToken)
            .WaitAsync(TimeSpan.FromSeconds(10));
    }

    private static List<MemoryVectorHit> Hits(IReadOnlyList<MemoryItem> items, double similarity) =>
        items.Select(item => new MemoryVectorHit(item.Id, similarity)).ToList();
}
