// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.Memory;
using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Api.Domain.Memory;
using CogiArt.Ratio.Api.Infrastructure.Persistence.Memory;
using CogiArt.Ratio.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace CogiArt.Ratio.Tests.Memory;

/// <summary>
/// Concurrent writes of one owner against <c>ratio_test</c>, each from its own store and database context as two requests would be:
/// two activations at the cap store exactly one item, two accepts of one candidate store exactly one item, and concurrent offers never
/// show more than the per-conversation limit.
/// </summary>
[TestFixture]
[NonParallelizable]
public class MemoryStoreConcurrencyTests
{
    private const int Owner = 1;
    private const int Rounds = 8;
    private const int Contenders = 4;
    private static readonly TimeSpan ReaderGrace = TimeSpan.FromMilliseconds(500);
    private static readonly DateTimeOffset Start = new(2026, 12, 19, 10, 0, 0, TimeSpan.Zero);
    private readonly MemoryOwnerLocks _locks = new();
    private ManualClock _clock = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _clock = new ManualClock(Start);
    }

    [Test]
    public async Task Two_concurrent_activations_with_room_for_one_store_exactly_one_item_within_the_block_cap()
    {
        var last = await FillToCapAsync();
        for (var round = 0; round < Rounds; round++)
        {
            (await Store().WithdrawItemAsync(Owner, last.Id, CancellationToken.None)).ShouldBe(MemoryOutcome.Done);
            var results = await Task.WhenAll(
                Enumerable.Range(0, 2).Select(index => Task.Run(() => Store().ActivateItemAsync(Command(Text(round, index)), CancellationToken.None))));

            results.Count(result => result.Outcome == MemoryOutcome.Done).ShouldBe(1);
            results.Count(result => result.Outcome == MemoryOutcome.CapReached).ShouldBe(1);
            var texts = (await Store().ActiveItemsAsync(Owner, CancellationToken.None)).Select(item => item.Text).ToList();
            MemoryPromptBlock.Fits(texts).ShouldBeTrue();
            last = results.Single(result => result.Outcome == MemoryOutcome.Done).Item!;
        }
    }

    [Test]
    public async Task Concurrent_accepts_of_one_candidate_store_exactly_one_item()
    {
        for (var round = 0; round < Rounds; round++)
        {
            var candidate = await AddCandidateAsync($"Candidate {round}.");
            var results = await Task.WhenAll(Enumerable.Range(0, Contenders).Select(index => Task.Run(() => Store().ActivateItemAsync(
                new MemoryActivation(
                    Owner, MemoryKind.Rule, $"Accepted {round} {index}.", "q", MemoryItemOrigin.Proposed, candidate.Id, MemoryCandidateStatus.Accepted, null, []),
                CancellationToken.None))));

            results.Count(result => result.Outcome == MemoryOutcome.Done).ShouldBe(1);
            results.Count(result => result.Outcome == MemoryOutcome.NotFound).ShouldBe(Contenders - 1);
            await using var context = TestDatabase.CreateContext();
            (await context.Set<MemoryItem>().CountAsync(item => item.CandidateId == candidate.Id)).ShouldBe(1);
        }
    }

    [Test]
    public async Task Expiry_writes_of_the_listing_reads_wait_for_the_owner_lock()
    {
        var candidate = await AddCandidateAsync("Prefer bullet points.");
        _clock.Now = Start.AddDays(MemoryLimits.CandidateExpiryDays + 1);
        var release = new TaskCompletionSource();
        var held = new TaskCompletionSource();
        var holder = _locks.RunAsync(Owner, async () =>
        {
            held.SetResult();
            await release.Task;
            return true;
        }, CancellationToken.None);
        await held.Task;

        var readers = new Task[]
        {
            Store().WaitingCandidatesAsync(Owner, CancellationToken.None),
            Store().FindWaitingCandidateAsync(Owner, candidate.Id, CancellationToken.None),
            Store().OverviewAsync(Owner, CancellationToken.None),
        };
        await Task.Delay(ReaderGrace);

        readers.ShouldAllBe(reader => !reader.IsCompleted);
        await using (var context = TestDatabase.CreateContext())
        {
            (await context.Set<MemoryCandidate>().SingleAsync()).Status.ShouldBe(MemoryCandidateStatus.Waiting);
        }

        release.SetResult();
        await holder;
        await Task.WhenAll(readers);
        await using var after = TestDatabase.CreateContext();
        (await after.Set<MemoryCandidate>().SingleAsync()).Status.ShouldBe(MemoryCandidateStatus.Expired);
    }

    [Test]
    public async Task Concurrent_offers_never_show_more_than_the_limit_per_conversation()
    {
        var conversation = Guid.NewGuid();
        for (var index = 0; index < MemoryLimits.DoseNormalMax; index++)
        {
            await AddCandidateAsync($"Proposal {index}.", conversation);
        }

        var offers = await Task.WhenAll(Enumerable.Range(0, Contenders)
            .Select(_ => Task.Run(() => Store().OfferAsync(Owner, conversation, [], [], CancellationToken.None))));

        offers.SelectMany(offer => offer.Cards).Count().ShouldBe(MemoryLimits.OffersPerConversation);
        await using var context = TestDatabase.CreateContext();
        (await context.Set<MemoryCandidate>().CountAsync(candidate => candidate.OfferedInConversation == conversation))
            .ShouldBe(MemoryLimits.OffersPerConversation);
    }

    private static string Text(int round, int index) => $"{round}{index} " + new string('z', MemoryLimits.ItemMaxChars - 3);

    private MemoryStore Store() => new(TestDatabase.CreateContext(), _clock, _locks);

    private static MemoryActivation Command(string text) =>
        new(Owner, MemoryKind.Rule, text, "q", MemoryItemOrigin.OwnerCommand, null, null, null, []);

    private async Task<MemoryItem> FillToCapAsync()
    {
        MemoryItem? last = null;
        for (var stored = 0; ; stored++)
        {
            var result = await Store().ActivateItemAsync(Command($"{stored:D3} " + new string('y', MemoryLimits.ItemMaxChars - 4)), CancellationToken.None);
            if (result.Outcome != MemoryOutcome.Done)
            {
                return last!;
            }

            last = result.Item;
        }
    }

    private async Task<MemoryCandidate> AddCandidateAsync(string text, Guid? from = null) =>
        (await Store().AddCandidateAsync(
            new MemoryCandidate
            {
                Id = Guid.NewGuid(), OwnerId = Owner, Kind = MemoryKind.Preference, ProposedText = text, OriginQuote = "original " + text,
                Origin = MemoryCandidateOrigin.Proposed, ConversationId = from ?? Guid.NewGuid(), Status = MemoryCandidateStatus.Waiting,
                CreatedUtc = _clock.Now.UtcDateTime, ExpiresUtc = _clock.Now.UtcDateTime.AddDays(MemoryLimits.CandidateExpiryDays),
            },
            CancellationToken.None))!;
}
