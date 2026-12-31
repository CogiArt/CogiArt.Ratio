// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.Memory;
using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Api.Domain.Memory;
using CogiArt.Ratio.Api.Infrastructure.Persistence.Memory;
using CogiArt.Ratio.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace CogiArt.Ratio.Tests.Memory;

/// <summary>
/// The dose of the cards against <c>ratio_test</c>: the number of proposals of one conversation decides between cards only, two cards
/// and a line, and one collecting card; answered ones count and the state does not go back while the candidates it was stored on exist; facts, pasted cards, other conversations
/// and other owners stay outside; the two cards are the first the pass named; the handed-out state is stored and counted.
/// </summary>
[TestFixture]
[NonParallelizable]
public class MemoryDoseStoreTests
{
    private const int Owner = 1;
    private const int OtherOwner = 2;
    private static readonly DateTimeOffset Start = new(2026, 12, 29, 10, 0, 0, TimeSpan.Zero);
    private readonly MemoryOwnerLocks _locks = new();
    private ManualClock _clock = null!;
    private Guid _conversation;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _clock = new ManualClock(Start);
        _conversation = Guid.NewGuid();
    }

    [TestCase(0, 0, null)]
    [TestCase(1, 1, null)]
    [TestCase(2, 2, null)]
    [TestCase(3, 2, MemoryDose.Normal)]
    [TestCase(5, 2, MemoryDose.Normal)]
    [TestCase(6, 0, MemoryDose.Many)]
    public async Task The_number_of_proposals_of_a_conversation_decides_cards_line_or_collecting_card(int proposals, int cards, MemoryDose? shown)
    {
        var ids = await AddManyAsync(proposals);

        var offer = await OfferAsync(ids);

        offer.Cards.Count.ShouldBe(cards);
        offer.Dose.ShouldBe(shown);
        (await StoredDosesAsync()).ShouldBe(Enumerable.Repeat<MemoryDose?>(shown ?? MemoryDose.Few, proposals));
    }

    [Test]
    public async Task Answered_proposals_count_the_shown_cards_stay_and_the_state_moves_on_across_passes()
    {
        var first = await AddManyAsync(2);
        var shown = (await OfferAsync(first)).Cards.Select(card => card.Id).ToList();
        foreach (var id in shown)
        {
            (await Store().RejectCandidateAsync(Owner, id, CancellationToken.None)).ShouldBe(MemoryOutcome.Done);
        }

        var third = await AddAsync("Third.");
        var line = await OfferAsync([third]);

        line.Cards.ShouldBeEmpty();
        line.Dose.ShouldBe(MemoryDose.Normal);
        (await DoseOfAsync(third)).ShouldBe(MemoryDose.Normal);
        (await CurrentAsync()).ShouldBe((1, 1));

        var more = await AddManyAsync(3, "later");
        var collecting = await OfferAsync(more);

        collecting.Cards.ShouldBeEmpty();
        collecting.Dose.ShouldBe(MemoryDose.Many);
        (await CurrentAsync()).ShouldBe((4, 4));
        await using var context = TestDatabase.CreateContext();
        (await context.Set<MemoryCandidate>().Where(row => row.OfferedInConversation == _conversation).Select(row => row.Id).ToListAsync())
            .ShouldBe(shown, ignoreOrder: true);
    }

    [Test]
    public async Task The_state_does_not_go_back_when_an_answered_proposal_is_deleted()
    {
        var ids = await AddManyAsync(6);
        await OfferAsync(ids);
        await Store().RejectCandidateAsync(Owner, ids[0], CancellationToken.None);
        (await Store().DeleteCandidateAsync(Owner, ids[0], CancellationToken.None)).ShouldBe(MemoryOutcome.Done);

        var later = await AddAsync("After the deletion.");
        var offer = await OfferAsync([later]);

        offer.Dose.ShouldBe(MemoryDose.Many);
        offer.Cards.ShouldBeEmpty();
    }

    [Test]
    public async Task A_step_that_hands_out_nothing_new_brings_no_line_again_and_a_left_over_one_does()
    {
        var ids = await AddManyAsync(3);
        (await OfferAsync(ids)).Dose.ShouldBe(MemoryDose.Normal);

        (await OfferAsync([])).Dose.ShouldBeNull();

        await AddAsync("Left over by a failed pass.");
        (await OfferAsync([])).Dose.ShouldBe(MemoryDose.Normal);
        (await CurrentAsync()).ShouldBe((2, 4));
    }

    [Test]
    public async Task Facts_pasted_cards_other_conversations_and_other_owners_stay_outside_the_count()
    {
        var own = await AddManyAsync(2);
        await AddAsync("A fact.", fact: true, conversation: Guid.NewGuid());
        await AddAsync("Pasted card.", origin: MemoryCandidateOrigin.PastedByCommand, offeredIn: _conversation);
        await AddAsync("Elsewhere.", conversation: Guid.NewGuid());
        await AddAsync("Foreign.", owner: OtherOwner);

        var offer = await OfferAsync(own);

        offer.Dose.ShouldBeNull();
        offer.Cards.Select(card => card.ProposedText).ShouldBe(["Proposal 0.", "Proposal 1.", "A fact."]);
        (await CurrentAsync()).ShouldBe((0, 3));
    }

    [Test]
    public async Task The_two_cards_are_the_first_the_pass_named_and_earlier_unshown_ones_come_before_them()
    {
        var third = await AddAsync("Third named.", id: new Guid("00000000-0000-0000-0000-000000000001"));
        var second = await AddAsync("Second named.", id: new Guid("00000000-0000-0000-0000-000000000002"));
        var first = await AddAsync("First named.", id: new Guid("00000000-0000-0000-0000-000000000003"));

        (await OfferAsync([first, second, third])).Cards.Select(card => card.ProposedText).ShouldBe(["First named.", "Second named."]);

        _conversation = Guid.NewGuid();
        await AddAsync("Left over.");
        _clock.Now = Start.AddMinutes(1);
        var a = await AddAsync("Newer A.");
        var b = await AddAsync("Newer B.");

        (await OfferAsync([b, a])).Cards.Select(card => card.ProposedText).ShouldBe(["Left over.", "Newer B."]);
    }

    [Test]
    public async Task Leftovers_of_other_conversations_once_shown_here_do_not_take_the_places_of_its_own_proposals()
    {
        await AddAsync("Leftover one.", conversation: Guid.NewGuid(), offeredIn: _conversation);
        await AddAsync("Leftover two.", conversation: Guid.NewGuid(), offeredIn: _conversation);
        var own = await AddAsync("Its own.");

        var offer = await OfferAsync([own]);

        offer.Cards.Select(card => card.Id).ShouldBe([own]);
        offer.Dose.ShouldBeNull();
    }

    [Test]
    public async Task A_direct_command_that_accepts_a_handed_out_proposal_counts_in_no_state()
    {
        var ids = await AddManyAsync(3);
        await OfferAsync(ids);
        var candidate = (await Store().FindWaitingCandidateAsync(Owner, ids[0], CancellationToken.None))!;
        (await Store().ActivateItemAsync(
            new MemoryActivation(
                Owner, candidate.Kind, candidate.ProposedText, candidate.OriginQuote, MemoryItemOrigin.OwnerCommand, candidate.Id,
                MemoryCandidateStatus.Accepted, null, []),
            CancellationToken.None)).Outcome.ShouldBe(MemoryOutcome.Done);

        var normal = (await Store().OverviewAsync(Owner, CancellationToken.None)).CountsByDose.Single(row => row.Dose == MemoryDose.Normal);

        (normal.Proposed, normal.Kept).ShouldBe((2, 0));
    }

    [Test]
    public async Task The_live_numbers_leave_out_overdue_answered_and_foreign_candidates()
    {
        var ids = await AddManyAsync(4);
        await OfferAsync(ids);
        await AddAsync("Elsewhere.", conversation: Guid.NewGuid());
        (await CurrentAsync()).ShouldBe((2, 4));

        await Store().RejectCandidateAsync(Owner, ids[3], CancellationToken.None);
        (await CurrentAsync()).ShouldBe((1, 3));
        var foreign = await Store().CurrentAsync(OtherOwner, [], [], _conversation, CancellationToken.None);
        (foreign.UnshownProposals, foreign.WaitingInConversation).ShouldBe((0, 0));

        _clock.Now = Start.AddDays(MemoryLimits.CandidateExpiryDays + 1);
        (await CurrentAsync()).ShouldBe((0, 0));
    }

    [Test]
    public async Task The_overview_counts_proposals_by_their_end_per_state_and_leaves_rows_without_a_state_out()
    {
        var few = await AddManyAsync(2);
        await OfferAsync(few);
        await KeepAsync(few[0]);
        _conversation = Guid.NewGuid();
        var normal = await AddManyAsync(3, "normal");
        await OfferAsync(normal);
        await KeepAsync(normal[2]);
        await Store().RejectCandidateAsync(Owner, normal[1], CancellationToken.None);
        await AddAsync("Never handed out.", conversation: Guid.NewGuid());

        var counts = (await Store().OverviewAsync(Owner, CancellationToken.None)).CountsByDose;

        counts.ShouldBe(
        [
            new MemoryDoseCounts(MemoryDose.Few, 1, MemoryLimits.DoseFewMax, 2, 1, 0, 0),
            new MemoryDoseCounts(MemoryDose.Normal, MemoryLimits.DoseFewMax + 1, MemoryLimits.DoseNormalMax, 3, 1, 1, 0),
            new MemoryDoseCounts(MemoryDose.Many, MemoryLimits.DoseNormalMax + 1, null, 0, 0, 0, 0),
        ]);
    }

    [Test]
    public void An_unavailable_store_keeps_the_dose_of_the_run_and_shows_no_number()
    {
        var view = new RunMemoryView(RunMemoryState.Done, [], [], [], false, [], Dose: MemoryDose.Many, DoseCount: 6);

        var dropped = RunMemoryCurrent.Unavailable(view);

        dropped.Dose.ShouldBe(MemoryDose.Many);
        dropped.DoseCount.ShouldBe(0);
    }

    private async Task<List<Guid>> AddManyAsync(int count, string prefix = "Proposal")
    {
        var ids = new List<Guid>();
        for (var index = 0; index < count; index++)
        {
            _clock.Now = _clock.Now.AddSeconds(1);
            ids.Add(await AddAsync($"{prefix} {index}."));
        }

        return ids;
    }

    private async Task<Guid> AddAsync(
        string text, Guid? id = null, Guid? conversation = null, bool fact = false, MemoryCandidateOrigin origin = MemoryCandidateOrigin.Proposed,
        Guid? offeredIn = null, int owner = Owner) =>
        (await Store().AddCandidateAsync(
            new MemoryCandidate
            {
                Id = id ?? Guid.NewGuid(), OwnerId = owner, Kind = MemoryKind.Preference, ProposedText = text, OriginQuote = "original " + text,
                Origin = origin, ConversationId = conversation ?? _conversation, Status = MemoryCandidateStatus.Waiting,
                OfferedInConversation = offeredIn, CreatedUtc = _clock.Now.UtcDateTime,
                ExpiresUtc = _clock.Now.UtcDateTime.AddDays(MemoryLimits.CandidateExpiryDays), IsOwnerFact = fact,
            },
            CancellationToken.None))!.Id;

    private Task<MemoryOffer> OfferAsync(IReadOnlyList<Guid> passIds) => Store().OfferAsync(Owner, _conversation, passIds, [], CancellationToken.None);

    private async Task<(int Unshown, int Waiting)> CurrentAsync()
    {
        var current = await Store().CurrentAsync(Owner, [], [], _conversation, CancellationToken.None);
        return (current.UnshownProposals, current.WaitingInConversation);
    }

    private async Task KeepAsync(Guid candidateId)
    {
        var candidate = (await Store().FindWaitingCandidateAsync(Owner, candidateId, CancellationToken.None))!;
        (await Store().ActivateItemAsync(
            new MemoryActivation(
                Owner, candidate.Kind, candidate.ProposedText, candidate.OriginQuote, MemoryItemOrigin.Proposed, candidate.Id,
                MemoryCandidateStatus.Accepted, null, []),
            CancellationToken.None)).Outcome.ShouldBe(MemoryOutcome.Done);
    }

    private async Task<List<MemoryDose?>> StoredDosesAsync()
    {
        await using var context = TestDatabase.CreateContext();
        return await context.Set<MemoryCandidate>().Where(row => row.ConversationId == _conversation).Select(row => row.Dose).ToListAsync();
    }

    private static async Task<MemoryDose?> DoseOfAsync(Guid id)
    {
        await using var context = TestDatabase.CreateContext();
        return await context.Set<MemoryCandidate>().Where(row => row.Id == id).Select(row => row.Dose).SingleAsync();
    }

    private MemoryStore Store() => new(TestDatabase.CreateContext(), _clock, _locks);
}
