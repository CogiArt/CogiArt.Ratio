// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Application.Memory;
using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Api.Domain.Memory;
using CogiArt.Ratio.Api.Infrastructure.Persistence.Memory;
using CogiArt.Ratio.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace CogiArt.Ratio.Tests.Memory;

/// <summary>
/// The memory store against <c>ratio_test</c>: activation (text cap, duplicate, block cap, from a candidate with accept or change,
/// replacing an item), rejection, lazy expiry of candidates older than 90 days, at most two proposal cards per conversation (the
/// card of a pasted command does not count), the counts of the memory page, withdraw and the two deletes.
/// </summary>
[TestFixture]
[NonParallelizable]
public class MemoryStoreTests
{
    private const int Owner = 1;
    private static readonly DateTimeOffset Start = new(2026, 12, 19, 10, 0, 0, TimeSpan.Zero);
    private ManualClock _clock = null!;
    private readonly MemoryOwnerLocks _locks = new();

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _clock = new ManualClock(Start);
    }

    [Test]
    public async Task Counting_the_waiting_ones_leaves_an_overdue_row_as_it_is_and_takes_the_boundary_as_the_expiry_does()
    {
        var now = Start.UtcDateTime;
        var atBoundary = await SeedWaitingAsync(now);
        var overdue = await SeedWaitingAsync(now.AddMilliseconds(-1));
        await SeedWaitingAsync(now.AddDays(1));

        (await Store().CountWaitingAsync(Owner, CancellationToken.None)).ShouldBe(2);

        await using (var context = TestDatabase.CreateContext())
        {
            var row = await context.Set<MemoryCandidate>().SingleAsync(candidate => candidate.Id == overdue);
            row.Status.ShouldBe(MemoryCandidateStatus.Waiting);
            row.DecidedUtc.ShouldBeNull();
            row.CreatedUtc.ShouldBe(now);
            row.ExpiresUtc.ShouldBe(now.AddMilliseconds(-1));
        }

        var listed = (await Store().OverviewAsync(Owner, CancellationToken.None)).Candidates
            .Where(candidate => candidate.Status == MemoryCandidateStatus.Waiting).ToList();
        listed.Count.ShouldBe(2);
        listed.Select(candidate => candidate.Id).ShouldContain(atBoundary);
        (await Store().CountWaitingAsync(Owner, CancellationToken.None)).ShouldBe(listed.Count);
    }

    private static async Task<Guid> SeedWaitingAsync(DateTime expiresUtc)
    {
        var candidate = new MemoryCandidate
        {
            Id = Guid.NewGuid(), OwnerId = Owner, Kind = MemoryKind.Preference, ProposedText = "Text " + Guid.NewGuid(), OriginQuote = "Original",
            Origin = MemoryCandidateOrigin.Proposed, ConversationId = Guid.NewGuid(), Status = MemoryCandidateStatus.Waiting,
            CreatedUtc = Start.UtcDateTime, ExpiresUtc = expiresUtc,
        };
        await using var context = TestDatabase.CreateContext();
        context.Add(candidate);
        await context.SaveChangesAsync();
        return candidate.Id;
    }

    [Test]
    public async Task A_command_item_is_stored_active_with_its_dates()
    {
        var result = await Store().ActivateItemAsync(Command("Address customers formally."), CancellationToken.None);

        result.Outcome.ShouldBe(MemoryOutcome.Done);
        var item = await Single<MemoryItem>();
        item.Status.ShouldBe(MemoryItemStatus.Active);
        item.Origin.ShouldBe(MemoryItemOrigin.OwnerCommand);
        item.OriginQuote.ShouldBe("Kunden immer per Sie.");
        item.ReviewUtc.ShouldBe(Start.UtcDateTime.AddDays(MemoryLimits.ReviewAfterDays));
    }

    [Test]
    public async Task Too_long_empty_and_duplicate_texts_are_refused()
    {
        (await Store().ActivateItemAsync(Command(new string('x', 301)), CancellationToken.None)).Outcome.ShouldBe(MemoryOutcome.TextInvalid);
        (await Store().ActivateItemAsync(Command("  "), CancellationToken.None)).Outcome.ShouldBe(MemoryOutcome.TextInvalid);
        (await Store().ActivateItemAsync(Command("Keep answers short."), CancellationToken.None)).Outcome.ShouldBe(MemoryOutcome.Done);
        (await Store().ActivateItemAsync(Command("keep answers short. "), CancellationToken.None)).Outcome.ShouldBe(MemoryOutcome.Duplicate);
    }

    [Test]
    public async Task Texts_that_differ_only_in_inner_whitespace_or_case_are_duplicates_on_activation()
    {
        (await Store().ActivateItemAsync(Command("Keep answers short."), CancellationToken.None)).Outcome.ShouldBe(MemoryOutcome.Done);
        (await Store().ActivateItemAsync(Command("keep  answers\tshort."), CancellationToken.None)).Outcome.ShouldBe(MemoryOutcome.Duplicate);
    }

    [Test]
    public async Task A_change_to_a_text_that_differs_only_in_inner_whitespace_or_case_is_a_duplicate()
    {
        (await Store().ActivateItemAsync(Command("Keep answers short."), CancellationToken.None)).Outcome.ShouldBe(MemoryOutcome.Done);
        var second = await Store().ActivateItemAsync(Command("Use metric units."), CancellationToken.None);

        (await Store().ChangeItemAsync(Owner, second.Item!.Id, "KEEP  answers short.", MessageSegmentKind.Speech, null, null, CancellationToken.None)).ShouldBe(MemoryOutcome.Duplicate);
    }

    [Test]
    public async Task The_block_cap_refuses_a_new_item_and_keeps_every_stored_one()
    {
        var stored = 0;
        MemoryOutcome outcome;
        do
        {
            outcome = (await Store().ActivateItemAsync(Command($"{stored:D3} " + new string('y', 290)), CancellationToken.None)).Outcome;
            stored += outcome == MemoryOutcome.Done ? 1 : 0;
        }
        while (outcome == MemoryOutcome.Done);

        outcome.ShouldBe(MemoryOutcome.CapReached);
        var texts = (await Store().ActiveItemsAsync(Owner, CancellationToken.None)).Select(item => item.Text).ToList();
        texts.Count.ShouldBe(stored);
        MemoryPromptBlock.Fits(texts).ShouldBeTrue();
    }

    [Test]
    public async Task An_accepted_entry_keeps_the_day_its_sentence_was_said_and_a_new_sentence_brings_its_own()
    {
        var late = await AddCandidateAsync("The owner has a meeting tomorrow.");
        var repeated = await AddCandidateAsync("Atlas starts next Friday.");
        _clock.Now = Start.AddDays(3);

        var accepted = (await Store().ActivateItemAsync(FromCandidate(late, late.ProposedText, MemoryCandidateStatus.Accepted), CancellationToken.None)).Item!;
        var said = (await Store().ActivateItemAsync(
            FromCandidate(repeated, repeated.ProposedText, MemoryCandidateStatus.Accepted) with { OriginQuote = "Another sentence." }, CancellationToken.None)).Item!;

        accepted.CreatedUtc.ShouldBe(Start.UtcDateTime);
        accepted.ChangedUtc.ShouldBe(Start.AddDays(3).UtcDateTime);
        said.CreatedUtc.ShouldBe(Start.AddDays(3).UtcDateTime);
    }

    [Test]
    public async Task Accepting_and_changing_a_candidate_activates_its_text_and_records_the_decision()
    {
        var accepted = await AddCandidateAsync("Keep answers short.");
        var changed = await AddCandidateAsync("Use metric units.");

        (await Store().ActivateItemAsync(FromCandidate(accepted, accepted.ProposedText, MemoryCandidateStatus.Accepted), CancellationToken.None))
            .Outcome.ShouldBe(MemoryOutcome.Done);
        (await Store().ActivateItemAsync(FromCandidate(changed, "Verwende metrische Einheiten.", MemoryCandidateStatus.Changed), CancellationToken.None))
            .Outcome.ShouldBe(MemoryOutcome.Done);

        await using var context = TestDatabase.CreateContext();
        (await context.Set<MemoryCandidate>().SingleAsync(row => row.Id == accepted.Id)).Status.ShouldBe(MemoryCandidateStatus.Accepted);
        (await context.Set<MemoryCandidate>().SingleAsync(row => row.Id == changed.Id)).Status.ShouldBe(MemoryCandidateStatus.Changed);
        (await context.Set<MemoryItem>().Select(item => item.Text).ToListAsync())
            .ShouldBe(["Keep answers short.", "Verwende metrische Einheiten."], ignoreOrder: true);
        (await Store().ActivateItemAsync(FromCandidate(accepted, accepted.ProposedText, MemoryCandidateStatus.Accepted), CancellationToken.None))
            .Outcome.ShouldBe(MemoryOutcome.NotFound);
    }

    [Test]
    public async Task A_candidate_that_replaces_an_item_withdraws_the_old_one()
    {
        var old = (await Store().ActivateItemAsync(Command("Answer in three sentences."), CancellationToken.None)).Item!;
        var candidate = await AddCandidateAsync("Answer in two sentences.", replaces: old.Id);

        (await Store().ActivateItemAsync(
                FromCandidate(candidate, candidate.ProposedText, MemoryCandidateStatus.Accepted) with { ReplacesItemId = old.Id }, CancellationToken.None))
            .Outcome.ShouldBe(MemoryOutcome.Done);

        (await Store().ActiveItemsAsync(Owner, CancellationToken.None)).Select(item => item.Text).ShouldBe(["Answer in two sentences."]);
    }

    [Test]
    public async Task A_replaced_item_names_its_successor_and_a_withdrawn_one_names_none()
    {
        var old = (await Store().ActivateItemAsync(Command("Answer in three sentences."), CancellationToken.None)).Item!;
        var next = (await Store().ActivateItemAsync(Command("Answer in two sentences.") with { ReplacesItemId = old.Id }, CancellationToken.None)).Item!;
        await Store().WithdrawItemAsync(Owner, next.Id, CancellationToken.None);

        var items = (await Store().OverviewAsync(Owner, CancellationToken.None)).Items;

        var replaced = items.Single(item => item.Id == old.Id);
        replaced.Status.ShouldBe(MemoryItemStatus.Withdrawn);
        replaced.SupersededById.ShouldBe(next.Id);
        replaced.SupersededByText.ShouldBe("Answer in two sentences.");
        var withdrawn = items.Single(item => item.Id == next.Id);
        withdrawn.SupersededById.ShouldBeNull();
        withdrawn.SupersededByText.ShouldBeNull();
    }

    [Test]
    public async Task A_replaced_text_can_be_proposed_again_because_the_owner_may_go_back_to_it()
    {
        var first = await AddCandidateAsync("The office is in Bern.");
        var old = (await Store().ActivateItemAsync(FromCandidate(first, first.ProposedText, MemoryCandidateStatus.Accepted), CancellationToken.None)).Item!;
        await Store().ActivateItemAsync(Command("The office is in Basel.") with { ReplacesItemId = old.Id }, CancellationToken.None);

        (await AddCandidateAsync("The office is in Bern.")).ShouldNotBeNull();
    }

    [Test]
    public async Task A_successor_deleted_for_good_leaves_the_replaced_item_without_a_text_to_show()
    {
        var old = (await Store().ActivateItemAsync(Command("Answer in three sentences."), CancellationToken.None)).Item!;
        var next = (await Store().ActivateItemAsync(Command("Answer in two sentences.") with { ReplacesItemId = old.Id }, CancellationToken.None)).Item!;
        await Store().WithdrawItemAsync(Owner, next.Id, CancellationToken.None);
        (await Store().DeleteItemAsync(Owner, next.Id, CancellationToken.None)).ShouldBe(MemoryOutcome.Done);

        (await Store().OverviewAsync(Owner, CancellationToken.None)).Items.Single().SupersededByText.ShouldBeNull();
    }

    [Test]
    public async Task A_rejected_candidate_stays_as_rejected_and_shows_in_the_recent_rejections()
    {
        var candidate = await AddCandidateAsync("Always sign with full name.");

        (await Store().RejectCandidateAsync(Owner, candidate.Id, CancellationToken.None)).ShouldBe(MemoryOutcome.Done);

        (await Store().RecentRejectionsAsync(Owner, MemoryLimits.PassMaxRejections, CancellationToken.None))
            .Select(row => row.ProposedText).ShouldBe(["Always sign with full name."]);
        (await Store().RejectCandidateAsync(Owner, candidate.Id, CancellationToken.None)).ShouldBe(MemoryOutcome.NotFound);
    }

    [Test]
    public async Task A_withdrawn_text_is_not_proposed_again()
    {
        var item = (await Store().ActivateItemAsync(Command("Keep answers short."), CancellationToken.None)).Item!;
        (await Store().WithdrawItemAsync(Owner, item.Id, CancellationToken.None)).ShouldBe(MemoryOutcome.Done);

        (await AddCandidateAsync("keep  answers short.")).ShouldBeNull();
        (await Store().WaitingCandidatesAsync(Owner, CancellationToken.None)).ShouldBeEmpty();
    }

    [Test]
    public async Task The_proposed_text_of_an_item_the_owner_changed_and_withdrew_is_not_proposed_again()
    {
        var candidate = await AddCandidateAsync("Use metric units.");
        var item = (await Store().ActivateItemAsync(FromCandidate(candidate, "Use metres.", MemoryCandidateStatus.Changed), CancellationToken.None)).Item!;
        (await Store().WithdrawItemAsync(Owner, item.Id, CancellationToken.None)).ShouldBe(MemoryOutcome.Done);

        (await AddCandidateAsync("Use metric units.")).ShouldBeNull();
        (await AddCandidateAsync("Use metres.")).ShouldBeNull();
    }

    [Test]
    public async Task The_owner_can_still_ask_for_a_withdrawn_text()
    {
        var item = (await Store().ActivateItemAsync(Command("Keep answers short."), CancellationToken.None)).Item!;
        await Store().WithdrawItemAsync(Owner, item.Id, CancellationToken.None);

        (await Store().ActivateItemAsync(Command("Keep answers short."), CancellationToken.None)).Outcome.ShouldBe(MemoryOutcome.Done);
    }

    [Test]
    public async Task A_text_rejected_long_ago_is_not_proposed_again()
    {
        var first = await AddCandidateAsync("Always sign with full name.");
        await Store().RejectCandidateAsync(Owner, first.Id, CancellationToken.None);
        for (var number = 0; number < MemoryLimits.PassMaxRejections; number++)
        {
            _clock.Now = _clock.Now.AddMinutes(1);
            var later = await AddCandidateAsync($"Rejected text {number}.");
            await Store().RejectCandidateAsync(Owner, later.Id, CancellationToken.None);
        }

        (await AddCandidateAsync("Always sign with full name.")).ShouldBeNull();
    }

    [Test]
    public async Task The_current_read_leaves_an_overdue_card_out_without_writing_and_the_overview_still_expires_it()
    {
        var candidate = await AddCandidateAsync("Prefer bullet points.");
        _clock.Now = Start.AddDays(MemoryLimits.CandidateExpiryDays + 1);

        var current = await Store().CurrentAsync(Owner, [candidate.Id], [], null, CancellationToken.None);

        current.WaitingCandidateIds.ShouldBeEmpty();
        await AssertCandidateStatusAsync(candidate.Id, MemoryCandidateStatus.Waiting);
        (await Single<MemoryCandidate>()).DecidedUtc.ShouldBeNull();

        (await Store().OverviewAsync(Owner, CancellationToken.None)).Counts.Expired.ShouldBe(1);
        await AssertCandidateStatusAsync(candidate.Id, MemoryCandidateStatus.Expired);
    }
    [Test]
    public async Task A_candidate_past_its_expiry_is_set_expired_when_candidates_are_listed()
    {
        var candidate = await AddCandidateAsync("Prefer bullet points.");
        _clock.Now = Start.AddDays(MemoryLimits.CandidateExpiryDays + 1);

        (await Store().WaitingCandidatesAsync(Owner, CancellationToken.None)).ShouldBeEmpty();

        (await Single<MemoryCandidate>()).Status.ShouldBe(MemoryCandidateStatus.Expired);
        (await Store().OverviewAsync(Owner, CancellationToken.None)).Counts.Expired.ShouldBe(1);
        (await Store().ActivateItemAsync(FromCandidate(candidate, candidate.ProposedText, MemoryCandidateStatus.Accepted), CancellationToken.None))
            .Outcome.ShouldBe(MemoryOutcome.NotFound);
    }

    [Test]
    public async Task Deleting_an_item_for_good_also_deletes_the_candidate_it_came_from()
    {
        var candidate = await AddCandidateAsync("Keep answers short.");
        var item = (await Store().ActivateItemAsync(FromCandidate(candidate, candidate.ProposedText, MemoryCandidateStatus.Accepted), CancellationToken.None)).Item!;
        var other = await AddCandidateAsync("Use metric units.");
        await Store().WithdrawItemAsync(Owner, item.Id, CancellationToken.None);

        (await Store().DeleteItemAsync(Owner, item.Id, CancellationToken.None)).ShouldBe(MemoryOutcome.Done);

        await using var context = TestDatabase.CreateContext();
        (await context.Set<MemoryItem>().CountAsync()).ShouldBe(0);
        (await context.Set<MemoryCandidate>().Select(row => row.Id).ToListAsync()).ShouldBe([other.Id]);
    }

    [Test]
    public async Task The_overview_lists_expired_candidates_apart_from_the_waiting_and_rejected_ones()
    {
        var expired = await AddCandidateAsync("Prefer bullet points.");
        _clock.Now = Start.AddDays(MemoryLimits.CandidateExpiryDays + 1);
        var waiting = await AddCandidateAsync("Use metric units.");

        var overview = await Store().OverviewAsync(Owner, CancellationToken.None);

        overview.Expired.Select(candidate => candidate.Id).ShouldBe([expired.Id]);
        overview.Expired.Single().Status.ShouldBe(MemoryCandidateStatus.Expired);
        overview.Candidates.Select(candidate => candidate.Id).ShouldBe([waiting.Id]);
    }

    [Test]
    public async Task A_conversation_is_offered_at_most_two_proposals_and_a_pasted_command_card_does_not_count()
    {
        var conversation = Guid.NewGuid();
        await AddCandidateAsync("One.", from: conversation);
        _clock.Now = Start.AddMinutes(1);
        await AddCandidateAsync("Two.", from: conversation);
        _clock.Now = Start.AddMinutes(2);
        await AddCandidateAsync("Three.", from: conversation);
        await AddCandidateAsync("Pasted card.", origin: MemoryCandidateOrigin.PastedByCommand, offeredIn: conversation);

        (await Store().OfferAsync(Owner, conversation, [], [], CancellationToken.None)).Cards.Select(row => row.ProposedText).ShouldBe(["One.", "Two."]);
        (await Store().OfferAsync(Owner, conversation, [], [], CancellationToken.None)).Cards.ShouldBeEmpty();
        (await Store().OfferAsync(Owner, Guid.NewGuid(), [], [], CancellationToken.None)).Cards.ShouldBeEmpty();
    }

    [Test]
    public async Task Deciding_the_offered_proposals_does_not_free_the_conversation_for_more()
    {
        var conversation = Guid.NewGuid();
        await AddCandidateAsync("One.", from: conversation);
        await AddCandidateAsync("Two.", from: conversation);
        await AddCandidateAsync("Three.", from: conversation);
        var offered = (await Store().OfferAsync(Owner, conversation, [], [], CancellationToken.None)).Cards;
        offered.Count.ShouldBe(2);
        await using (var db = TestDatabase.CreateContext())
        {
            await db.Set<MemoryCandidate>().Where(candidate => candidate.OfferedInConversation == conversation)
                .ExecuteUpdateAsync(update => update.SetProperty(candidate => candidate.Status, MemoryCandidateStatus.Rejected));
        }

        (await Store().OfferAsync(Owner, conversation, [], [], CancellationToken.None)).Cards.ShouldBeEmpty();
    }

    [Test]
    public async Task The_counts_cover_proposals_only()
    {
        var kept = await AddCandidateAsync("Kept.");
        var rejected = await AddCandidateAsync("Rejected.");
        await AddCandidateAsync("Waiting.");
        var pasted = await AddCandidateAsync("Pasted.", origin: MemoryCandidateOrigin.PastedByCommand);
        await Store().ActivateItemAsync(FromCandidate(kept, kept.ProposedText, MemoryCandidateStatus.Accepted), CancellationToken.None);
        await Store().RejectCandidateAsync(Owner, rejected.Id, CancellationToken.None);
        await Store().ActivateItemAsync(
            FromCandidate(pasted, pasted.ProposedText, MemoryCandidateStatus.Accepted) with { Origin = MemoryItemOrigin.PastedByCommand }, CancellationToken.None);

        var overview = await Store().OverviewAsync(Owner, CancellationToken.None);

        overview.Counts.ShouldBe(new MemoryCounts(3, 1, 1, 0));
        overview.Items.Count.ShouldBe(2);
        overview.Candidates.Select(candidate => candidate.Status)
            .ShouldBe([MemoryCandidateStatus.Rejected, MemoryCandidateStatus.Waiting], ignoreOrder: true);
    }

    [Test]
    public async Task A_change_proposal_shows_the_text_of_the_active_item_it_replaces_and_nothing_otherwise()
    {
        var old = (await Store().ActivateItemAsync(Command("Answer in three sentences."), CancellationToken.None)).Item!;
        var gone = (await Store().ActivateItemAsync(Command("Greet by first name."), CancellationToken.None)).Item!;
        await Store().WithdrawItemAsync(Owner, gone.Id, CancellationToken.None);
        await AddCandidateAsync("Answer in two sentences.", replaces: old.Id);
        await AddCandidateAsync("Greet formally.", replaces: gone.Id);
        await AddCandidateAsync("Never name the price.", replaces: Guid.NewGuid());
        await AddCandidateAsync("Plain proposal.");

        var candidates = (await Store().OverviewAsync(Owner, CancellationToken.None)).Candidates;

        candidates.Select(candidate => (candidate.ProposedText, candidate.ReplacesText)).ShouldBe(
            [
                ("Answer in two sentences.", "Answer in three sentences."),
                ("Greet formally.", null),
                ("Never name the price.", null),
                ("Plain proposal.", null),
            ],
            ignoreOrder: true);
    }

    [Test]
    public async Task A_candidate_whose_replaced_item_is_withdrawn_is_refused_and_nothing_changes()
    {
        var gone = (await Store().ActivateItemAsync(Command("Greet by first name."), CancellationToken.None)).Item!;
        await Store().ActivateItemAsync(Command("Keep answers short."), CancellationToken.None);
        await Store().WithdrawItemAsync(Owner, gone.Id, CancellationToken.None);
        var candidate = await AddCandidateAsync("Greet formally.", replaces: gone.Id);

        (await Store().ActivateItemAsync(
                FromCandidate(candidate, candidate.ProposedText, MemoryCandidateStatus.Accepted) with { ReplacesItemId = gone.Id }, CancellationToken.None))
            .Outcome.ShouldBe(MemoryOutcome.ReplacedItemChanged);

        (await Store().ActiveItemsAsync(Owner, CancellationToken.None)).Select(item => item.Text).ShouldBe(["Keep answers short."]);
        await AssertCandidateStatusAsync(candidate.Id, MemoryCandidateStatus.Expired);
    }

    [Test]
    public async Task A_command_that_accepts_a_waiting_proposal_does_not_count_but_the_owners_click_does()
    {
        var byCommand = await AddCandidateAsync("Keep answers short.");
        var byClick = await AddCandidateAsync("Greet formally.");

        (await Store().OverviewAsync(Owner, CancellationToken.None)).Counts.ShouldBe(new MemoryCounts(2, 0, 0, 0));

        (await Store().ActivateItemAsync(
                FromCandidate(byCommand, byCommand.ProposedText, MemoryCandidateStatus.Accepted) with { Origin = MemoryItemOrigin.OwnerCommand },
                CancellationToken.None))
            .Outcome.ShouldBe(MemoryOutcome.Done);
        (await Store().OverviewAsync(Owner, CancellationToken.None)).Counts.ShouldBe(new MemoryCounts(1, 0, 0, 0));

        (await Store().ActivateItemAsync(
                FromCandidate(byClick, byClick.ProposedText, MemoryCandidateStatus.Accepted), CancellationToken.None))
            .Outcome.ShouldBe(MemoryOutcome.Done);
        (await Store().OverviewAsync(Owner, CancellationToken.None)).Counts.ShouldBe(new MemoryCounts(1, 1, 0, 0));
    }

    [Test]
    public async Task A_long_lived_context_sees_a_replaced_item_changed_through_another_context()
    {
        var old = (await Store().ActivateItemAsync(Command("Answer in three sentences."), CancellationToken.None)).Item!;
        var other = (await Store().ActivateItemAsync(Command("Keep answers short."), CancellationToken.None)).Item!;
        var candidate = await AddCandidateAsync("Answer in two sentences.", replaces: old.Id);
        var longLived = Store();
        _clock.Now = _clock.Now.AddMinutes(1);
        (await longLived.ChangeItemAsync(Owner, other.Id, "Keep answers very short.", MessageSegmentKind.Speech, null, null, CancellationToken.None)).ShouldBe(MemoryOutcome.Done);
        _clock.Now = _clock.Now.AddMinutes(5);
        (await Store().ChangeItemAsync(Owner, old.Id, "Answer in four sentences.", MessageSegmentKind.Speech, null, null, CancellationToken.None)).ShouldBe(MemoryOutcome.Done);

        (await longLived.ActivateItemAsync(
                FromCandidate(candidate, candidate.ProposedText, MemoryCandidateStatus.Accepted) with { ReplacesItemId = old.Id }, CancellationToken.None))
            .Outcome.ShouldBe(MemoryOutcome.ReplacedItemChanged);

        (await Store().ActiveItemsAsync(Owner, CancellationToken.None)).Select(item => item.Text).ShouldBe(
            ["Answer in four sentences.", "Keep answers very short."], ignoreOrder: true);
        await AssertCandidateStatusAsync(candidate.Id, MemoryCandidateStatus.Expired);
    }

    [Test]
    [TestCase(MemoryCandidateStatus.Accepted)]
    [TestCase(MemoryCandidateStatus.Changed)]
    public async Task A_candidate_whose_replaced_item_was_changed_after_the_card_lapses_and_nothing_changes(MemoryCandidateStatus decision)
    {
        var old = (await Store().ActivateItemAsync(Command("Answer in three sentences."), CancellationToken.None)).Item!;
        var candidate = await AddCandidateAsync("Answer in two sentences.", replaces: old.Id);
        _clock.Now = _clock.Now.AddMinutes(5);
        await Store().ChangeItemAsync(Owner, old.Id, "Answer in four sentences.", MessageSegmentKind.Speech, null, null, CancellationToken.None);

        (await Store().ActivateItemAsync(
                FromCandidate(candidate, decision == MemoryCandidateStatus.Changed ? "Answer briefly." : candidate.ProposedText, decision) with { ReplacesItemId = old.Id },
                CancellationToken.None))
            .Outcome.ShouldBe(MemoryOutcome.ReplacedItemChanged);

        (await Store().ActiveItemsAsync(Owner, CancellationToken.None)).Select(item => item.Text).ShouldBe(["Answer in four sentences."]);
        await AssertCandidateStatusAsync(candidate.Id, MemoryCandidateStatus.Expired);
        (await Store().FindWaitingCandidateAsync(Owner, candidate.Id, CancellationToken.None)).ShouldBeNull();
        (await Store().OverviewAsync(Owner, CancellationToken.None)).Expired.Select(row => row.Id).ShouldBe([candidate.Id]);
    }

    [Test]
    public async Task A_lapsed_change_card_does_not_block_the_same_text_and_is_not_a_recent_rejection()
    {
        var old = (await Store().ActivateItemAsync(Command("Answer in three sentences."), CancellationToken.None)).Item!;
        var candidate = await AddCandidateAsync("Answer in two sentences.", replaces: old.Id);
        _clock.Now = _clock.Now.AddMinutes(5);
        await Store().ChangeItemAsync(Owner, old.Id, "Answer in four sentences.", MessageSegmentKind.Speech, null, null, CancellationToken.None);
        await Store().ActivateItemAsync(
            FromCandidate(candidate, candidate.ProposedText, MemoryCandidateStatus.Accepted) with { ReplacesItemId = old.Id }, CancellationToken.None);

        (await Store().RecentRejectionsAsync(Owner, MemoryLimits.PassMaxRejections, CancellationToken.None)).ShouldBeEmpty();
        var again = await AddCandidateAsync("Answer in two sentences.", replaces: old.Id);

        again.ShouldNotBeNull();
        again.Status.ShouldBe(MemoryCandidateStatus.Waiting);
    }

    [Test]
    public async Task A_candidate_without_a_replaced_item_is_unaffected_by_changes_to_other_items()
    {
        var other = (await Store().ActivateItemAsync(Command("Keep answers short."), CancellationToken.None)).Item!;
        var candidate = await AddCandidateAsync("Greet formally.");
        _clock.Now = _clock.Now.AddMinutes(5);
        await Store().ChangeItemAsync(Owner, other.Id, "Keep answers very short.", MessageSegmentKind.Speech, null, null, CancellationToken.None);

        (await Store().ActivateItemAsync(FromCandidate(candidate, candidate.ProposedText, MemoryCandidateStatus.Accepted), CancellationToken.None))
            .Outcome.ShouldBe(MemoryOutcome.Done);
    }

    [Test]
    public async Task Change_withdraw_and_the_deletes_follow_the_item_and_candidate_state()
    {
        var item = (await Store().ActivateItemAsync(Command("Keep answers short."), CancellationToken.None)).Item!;
        var rejected = await AddCandidateAsync("Rejected.");
        var waiting = await AddCandidateAsync("Waiting.");
        await Store().RejectCandidateAsync(Owner, rejected.Id, CancellationToken.None);

        (await Store().ChangeItemAsync(Owner, item.Id, "Keep answers very short.", MessageSegmentKind.Speech, null, null, CancellationToken.None)).ShouldBe(MemoryOutcome.Done);
        (await Store().DeleteItemAsync(Owner, item.Id, CancellationToken.None)).ShouldBe(MemoryOutcome.NotAllowed);
        (await Store().WithdrawItemAsync(Owner, item.Id, CancellationToken.None)).ShouldBe(MemoryOutcome.Done);
        (await Store().ChangeItemAsync(Owner, item.Id, "Again.", MessageSegmentKind.Speech, null, null, CancellationToken.None)).ShouldBe(MemoryOutcome.NotFound);
        (await Store().DeleteItemAsync(Owner, item.Id, CancellationToken.None)).ShouldBe(MemoryOutcome.Done);
        (await Store().DeleteCandidateAsync(Owner, waiting.Id, CancellationToken.None)).ShouldBe(MemoryOutcome.NotAllowed);
        (await Store().DeleteCandidateAsync(Owner, rejected.Id, CancellationToken.None)).ShouldBe(MemoryOutcome.Done);
        (await Store().DeleteItemAsync(2, Guid.NewGuid(), CancellationToken.None)).ShouldBe(MemoryOutcome.NotFound);

        await using var context = TestDatabase.CreateContext();
        (await context.Set<MemoryItem>().CountAsync()).ShouldBe(0);
        (await context.Set<MemoryCandidate>().Select(row => row.Id).ToListAsync()).ShouldBe([waiting.Id]);
    }

    [Test]
    public async Task Activates_a_project_with_its_cleaned_keywords()
    {
        var item = await ActivateAsync("Project Atlas is for the Spitex Zurich.", MemoryKind.Project, " Atlas ", "atlas", "Abgabe");

        (await ReadItemAsync(item.Id)).Keywords.ShouldBe(["Atlas", "Abgabe"]);
    }

    [Test]
    public async Task Refuses_a_project_without_usable_keywords()
    {
        (await Store().ActivateItemAsync(Command("Project Atlas.", MemoryKind.Project, "X"), CancellationToken.None))
            .Outcome.ShouldBe(MemoryOutcome.KeywordsInvalid);
        (await Store().ActivateItemAsync(Command("Project Atlas.", MemoryKind.Project), CancellationToken.None))
            .Outcome.ShouldBe(MemoryOutcome.KeywordsInvalid);

        await using var context = TestDatabase.CreateContext();
        (await context.Set<MemoryItem>().CountAsync()).ShouldBe(0);
    }

    [Test]
    public async Task Refuses_keywords_on_a_preference()
    {
        (await Store().ActivateItemAsync(Command("Keep answers short.", MemoryKind.Preference, "Atlas"), CancellationToken.None))
            .Outcome.ShouldBe(MemoryOutcome.KeywordsInvalid);

        await using var context = TestDatabase.CreateContext();
        (await context.Set<MemoryItem>().CountAsync()).ShouldBe(0);
    }

    [Test]
    public async Task An_invalid_keyword_list_does_not_expire_or_decide_the_card()
    {
        var card = await AddCandidateAsync("Project Atlas.", kind: MemoryKind.Project);

        (await Store().ActivateItemAsync(FromCandidate(card, card.ProposedText, MemoryCandidateStatus.Accepted), CancellationToken.None))
            .Outcome.ShouldBe(MemoryOutcome.KeywordsInvalid);

        await AssertCandidateStatusAsync(card.Id, MemoryCandidateStatus.Waiting);
    }

    [Test]
    public async Task An_owner_change_that_makes_the_replaced_decision_a_rule_replaces_across_the_group_boundary()
    {
        var decision = await ActivateAsync("Atlas uses the blue plan.", MemoryKind.Decision, "Atlas");
        var candidate = await AddCandidateAsync("Atlas uses the green plan.", replaces: decision.Id, kind: MemoryKind.Decision, keywords: "Atlas");

        var result = await Store().ActivateItemAsync(
            FromCandidate(candidate, "Always use the blue plan.", MemoryCandidateStatus.Changed) with { Kind = MemoryKind.Rule, ReplacesItemId = decision.Id, Keywords = [] },
            CancellationToken.None);

        result.Outcome.ShouldBe(MemoryOutcome.Done);
        (await ReadItemAsync(decision.Id)).Status.ShouldBe(MemoryItemStatus.Withdrawn);
        var active = await Store().ActiveItemsAsync(Owner, CancellationToken.None);
        active.Select(item => (item.Kind, item.Text)).ShouldBe([(MemoryKind.Rule, "Always use the blue plan.")]);
        await AssertCandidateStatusAsync(candidate.Id, MemoryCandidateStatus.Changed);
    }

    [Test]
    public async Task An_owner_change_into_a_full_always_on_block_is_refused_and_nothing_changes()
    {
        var decision = await ActivateAsync("Atlas uses the blue plan.", MemoryKind.Decision, "Atlas");
        await FillAlwaysOnAsync();
        var candidate = await AddCandidateAsync("Atlas uses the green plan.", replaces: decision.Id, kind: MemoryKind.Decision, keywords: "Atlas");

        var result = await Store().ActivateItemAsync(
            FromCandidate(candidate, new string('x', 290), MemoryCandidateStatus.Changed) with { Kind = MemoryKind.Rule, ReplacesItemId = decision.Id, Keywords = [] },
            CancellationToken.None);

        result.Outcome.ShouldBe(MemoryOutcome.CapReached);
        (await ReadItemAsync(decision.Id)).Status.ShouldBe(MemoryItemStatus.Active);
        await AssertCandidateStatusAsync(candidate.Id, MemoryCandidateStatus.Waiting);
        (await Store().ActiveItemsAsync(Owner, CancellationToken.None)).ShouldNotContain(item => item.Text == new string('x', 290));
    }

    [Test]
    public async Task Anchored_items_do_not_count_toward_the_always_on_block_on_activation()
    {
        var stored = await FillAlwaysOnAsync();

        stored.ShouldBeGreaterThan(0);
        (await Store().ActivateItemAsync(Command(new string('z', 290)), CancellationToken.None)).Outcome.ShouldBe(MemoryOutcome.CapReached);
        (await Store().ActivateItemAsync(Command(new string('p', 300), MemoryKind.Project, "Atlas"), CancellationToken.None))
            .Outcome.ShouldBe(MemoryOutcome.Done);
    }

    [Test]
    public async Task Anchored_items_do_not_count_toward_the_always_on_block_on_change()
    {
        await FillAlwaysOnAsync();
        for (var index = 0; index < 25; index++)
        {
            await ActivateAsync($"{index:D3} " + new string('p', 290), MemoryKind.Project, $"key{index}");
        }

        var rule = (await Store().ActiveItemsAsync(Owner, CancellationToken.None)).First(item => item.Kind == MemoryKind.Rule);

        (await Store().ChangeItemAsync(Owner, rule.Id, "Shorter rule.", MessageSegmentKind.Speech, null, null, CancellationToken.None)).ShouldBe(MemoryOutcome.Done);
    }

    [Test]
    public async Task Refuses_the_anchored_item_over_the_anchored_cap()
    {
        var now = _clock.Now.UtcDateTime;
        await using (var context = TestDatabase.CreateContext())
        {
            context.AddRange(Enumerable.Range(0, MemoryLimits.AnchoredMaxActive).Select(index => new MemoryItem
            {
                Id = Guid.NewGuid(), OwnerId = Owner, Kind = MemoryKind.Project, Text = $"Project {index}.", OriginQuote = "q",
                Origin = MemoryItemOrigin.OwnerCommand, Status = MemoryItemStatus.Active, CreatedUtc = now, ChangedUtc = now,
                ReviewUtc = now, Keywords = [$"key{index}"],
            }));
            await context.SaveChangesAsync();
        }

        (await Store().ActivateItemAsync(Command("One project too many.", MemoryKind.Project, "Extra"), CancellationToken.None))
            .Outcome.ShouldBe(MemoryOutcome.CapReached);
        (await Store().ActivateItemAsync(Command("Still a rule."), CancellationToken.None)).Outcome.ShouldBe(MemoryOutcome.Done);
    }

    [Test]
    public async Task Change_keeps_keywords_when_none_are_given_and_replaces_them_when_given()
    {
        var item = await ActivateAsync("Project Atlas.", MemoryKind.Project, "Atlas", "Abgabe");

        (await Store().ChangeItemAsync(Owner, item.Id, "Project Atlas, due in March.", MessageSegmentKind.Speech, null, null, CancellationToken.None)).ShouldBe(MemoryOutcome.Done);
        (await ReadItemAsync(item.Id)).Keywords.ShouldBe(["Atlas", "Abgabe"]);

        (await Store().ChangeItemAsync(Owner, item.Id, "Project Atlas, due in March.", MessageSegmentKind.Speech, null, ["Atlas", "deadline"], CancellationToken.None))
            .ShouldBe(MemoryOutcome.Done);
        (await ReadItemAsync(item.Id)).Keywords.ShouldBe(["Atlas", "deadline"]);
    }

    [Test]
    public async Task A_keyword_only_change_sets_changed_utc()
    {
        var item = await ActivateAsync("Project Atlas.", MemoryKind.Project, "Atlas");
        _clock.Now = _clock.Now.AddHours(1);

        (await Store().ChangeItemAsync(Owner, item.Id, "Project Atlas.", MessageSegmentKind.Speech, null, ["Atlas", "Zurich"], CancellationToken.None)).ShouldBe(MemoryOutcome.Done);

        var changed = await ReadItemAsync(item.Id);
        changed.Keywords.ShouldBe(["Atlas", "Zurich"]);
        changed.ChangedUtc.ShouldBe(_clock.Now.UtcDateTime);
        changed.ChangedUtc.ShouldBeGreaterThan(item.ChangedUtc);
    }

    [Test]
    public async Task Change_refuses_empty_keywords_for_a_project()
    {
        var item = await ActivateAsync("Project Atlas.", MemoryKind.Project, "Atlas");

        (await Store().ChangeItemAsync(Owner, item.Id, "Project Atlas, new.", MessageSegmentKind.Speech, null, [], CancellationToken.None)).ShouldBe(MemoryOutcome.KeywordsInvalid);
        (await Store().ChangeItemAsync(Owner, item.Id, "Project Atlas, new.", MessageSegmentKind.Speech, null, ["X"], CancellationToken.None)).ShouldBe(MemoryOutcome.KeywordsInvalid);

        var stored = await ReadItemAsync(item.Id);
        stored.Text.ShouldBe("Project Atlas.");
        stored.Keywords.ShouldBe(["Atlas"]);
    }

    [Test]
    public async Task Change_refuses_keywords_for_an_always_on_result()
    {
        var item = await ActivateAsync("Keep answers short.", MemoryKind.Rule);

        (await Store().ChangeItemAsync(Owner, item.Id, "Keep answers short.", MessageSegmentKind.Speech, null, ["Atlas"], CancellationToken.None)).ShouldBe(MemoryOutcome.KeywordsInvalid);
    }

    [Test]
    public async Task Change_of_kind_to_rule_clears_keywords_and_counts_the_item_in_the_always_on_block()
    {
        var item = await ActivateAsync("Project Atlas.", MemoryKind.Project, "Atlas");

        (await Store().ChangeItemAsync(Owner, item.Id, "Project Atlas.", MessageSegmentKind.Speech, MemoryKind.Rule, null, CancellationToken.None)).ShouldBe(MemoryOutcome.Done);

        var stored = await ReadItemAsync(item.Id);
        stored.Kind.ShouldBe(MemoryKind.Rule);
        stored.Keywords.ShouldBeEmpty();
    }

    [Test]
    public async Task Change_of_kind_to_rule_with_a_full_always_on_block_is_refused_and_changes_nothing()
    {
        await FillAlwaysOnAsync();
        var item = await ActivateAsync(new string('p', 300), MemoryKind.Project, "Atlas");

        (await Store().ChangeItemAsync(Owner, item.Id, item.Text, MessageSegmentKind.Speech, MemoryKind.Rule, null, CancellationToken.None)).ShouldBe(MemoryOutcome.CapReached);

        var stored = await ReadItemAsync(item.Id);
        stored.Kind.ShouldBe(MemoryKind.Project);
        stored.Keywords.ShouldBe(["Atlas"]);
        (await Store().ActiveItemsAsync(Owner, CancellationToken.None)).Single(row => row.Id == item.Id).Kind.ShouldBe(MemoryKind.Project);
    }

    [Test]
    public async Task Change_of_kind_to_project_needs_keywords()
    {
        var item = await ActivateAsync("Atlas is for the Spitex.", MemoryKind.Rule);

        (await Store().ChangeItemAsync(Owner, item.Id, item.Text, MessageSegmentKind.Speech, MemoryKind.Project, null, CancellationToken.None)).ShouldBe(MemoryOutcome.KeywordsInvalid);
        (await ReadItemAsync(item.Id)).Kind.ShouldBe(MemoryKind.Rule);

        (await Store().ChangeItemAsync(Owner, item.Id, item.Text, MessageSegmentKind.Speech, MemoryKind.Project, ["Atlas"], CancellationToken.None)).ShouldBe(MemoryOutcome.Done);
        var stored = await ReadItemAsync(item.Id);
        stored.Kind.ShouldBe(MemoryKind.Project);
        stored.Keywords.ShouldBe(["Atlas"]);
    }

    [Test]
    public async Task Change_of_kind_into_the_anchored_group_respects_the_anchored_cap_and_a_stay_does_not()
    {
        var now = _clock.Now.UtcDateTime;
        await using (var context = TestDatabase.CreateContext())
        {
            context.AddRange(Enumerable.Range(0, MemoryLimits.AnchoredMaxActive).Select(index => new MemoryItem
            {
                Id = Guid.NewGuid(), OwnerId = Owner, Kind = MemoryKind.Project, Text = $"Project {index}.", OriginQuote = "q",
                Origin = MemoryItemOrigin.OwnerCommand, Status = MemoryItemStatus.Active, CreatedUtc = now, ChangedUtc = now,
                ReviewUtc = now, Keywords = [$"key{index}"],
            }));
            await context.SaveChangesAsync();
        }

        var rule = await ActivateAsync("A rule.", MemoryKind.Rule);
        var project = (await Store().ActiveItemsAsync(Owner, CancellationToken.None)).First(item => item.Kind == MemoryKind.Project);

        (await Store().ChangeItemAsync(Owner, rule.Id, rule.Text, MessageSegmentKind.Speech, MemoryKind.Project, ["Extra"], CancellationToken.None)).ShouldBe(MemoryOutcome.CapReached);
        (await ReadItemAsync(rule.Id)).Kind.ShouldBe(MemoryKind.Rule);
        (await Store().ChangeItemAsync(Owner, project.Id, "Project renamed.", MessageSegmentKind.Speech, MemoryKind.Decision, null, CancellationToken.None)).ShouldBe(MemoryOutcome.Done);
    }

    [Test]
    public async Task The_duplicate_check_covers_every_kind()
    {
        await ActivateAsync("Keep answers short.", MemoryKind.Rule);

        (await Store().ActivateItemAsync(Command("keep answers short.", MemoryKind.Decision, "Answers"), CancellationToken.None))
            .Outcome.ShouldBe(MemoryOutcome.Duplicate);
    }

    [Test]
    public async Task A_candidate_keeps_its_keywords()
    {
        var card = await AddCandidateAsync("Project Atlas.", kind: MemoryKind.Project, keywords: ["Atlas", "Abgabe"]);

        var overview = await Store().OverviewAsync(Owner, CancellationToken.None);

        overview.Candidates.Single(candidate => candidate.Id == card.Id).Keywords.ShouldBe(["Atlas", "Abgabe"]);

        (await Store().ActivateItemAsync(FromCandidate(card, card.ProposedText, MemoryCandidateStatus.Accepted), CancellationToken.None))
            .Outcome.ShouldBe(MemoryOutcome.Done);
        (await Store().OverviewAsync(Owner, CancellationToken.None)).Items.Single().Keywords.ShouldBe(["Atlas", "Abgabe"]);
    }

    [Test]
    public async Task The_overview_counts_per_kind()
    {
        var keptProject = await AddCandidateAsync("Project Atlas.", kind: MemoryKind.Project, keywords: ["Atlas"]);
        var keptDecision = await AddCandidateAsync("Host at Hetzner.", kind: MemoryKind.Decision, keywords: ["Hetzner"]);
        var rejectedDecision = await AddCandidateAsync("Skip the invoices.", kind: MemoryKind.Decision, keywords: ["invoices"]);
        await AddCandidateAsync("Keep it short.", kind: MemoryKind.Preference);
        await AddCandidateAsync("Waiting rule.", kind: MemoryKind.Rule);
        await Store().ActivateItemAsync(FromCandidate(keptProject, keptProject.ProposedText, MemoryCandidateStatus.Accepted), CancellationToken.None);
        await Store().ActivateItemAsync(
            FromCandidate(keptDecision, keptDecision.ProposedText, MemoryCandidateStatus.Changed) with { Kind = MemoryKind.Rule, Keywords = [] },
            CancellationToken.None);
        await Store().RejectCandidateAsync(Owner, rejectedDecision.Id, CancellationToken.None);

        var overview = await Store().OverviewAsync(Owner, CancellationToken.None);

        overview.Counts.ShouldBe(new MemoryCounts(5, 2, 1, 0));
        overview.CountsByKind.ShouldBe(
            [
                new MemoryKindCounts(MemoryKind.Preference, 1, 0, 0, 0),
                new MemoryKindCounts(MemoryKind.Rule, 1, 0, 0, 0),
                new MemoryKindCounts(MemoryKind.Project, 1, 1, 0, 0),
                new MemoryKindCounts(MemoryKind.Decision, 2, 1, 1, 0),
            ]);
    }

    [Test]
    public async Task The_counts_per_kind_leave_out_commands_and_pasted_cards_like_the_totals()
    {
        var byCommand = await AddCandidateAsync("Project Atlas.", kind: MemoryKind.Project, keywords: ["Atlas"]);
        await AddCandidateAsync("Pasted project.", origin: MemoryCandidateOrigin.PastedByCommand, kind: MemoryKind.Project);
        await Store().ActivateItemAsync(
            FromCandidate(byCommand, byCommand.ProposedText, MemoryCandidateStatus.Accepted) with { Origin = MemoryItemOrigin.OwnerCommand },
            CancellationToken.None);

        var overview = await Store().OverviewAsync(Owner, CancellationToken.None);

        overview.Counts.ShouldBe(new MemoryCounts(0, 0, 0, 0));
        overview.CountsByKind.Count.ShouldBe(Enum.GetValues<MemoryKind>().Length);
        overview.CountsByKind.ShouldAllBe(counts => counts.Proposed == 0 && counts.Kept == 0 && counts.Rejected == 0 && counts.Expired == 0);
    }

    private static async Task AssertCandidateStatusAsync(Guid candidateId, MemoryCandidateStatus status)
    {
        await using var context = TestDatabase.CreateContext();
        (await context.Set<MemoryCandidate>().SingleAsync(row => row.Id == candidateId)).Status.ShouldBe(status);
    }

    private MemoryStore Store() => new(TestDatabase.CreateContext(), _clock, _locks);

    private static MemoryActivation Command(string text, MemoryKind kind = MemoryKind.Rule, params string[] keywords) =>
        new(Owner, kind, text, "Kunden immer per Sie.", MemoryItemOrigin.OwnerCommand, null, null, null, keywords);

    private static MemoryActivation FromCandidate(MemoryCandidate candidate, string text, MemoryCandidateStatus decision) =>
        new(Owner, candidate.Kind, text, candidate.OriginQuote, MemoryItemOrigin.Proposed, candidate.Id, decision, null, candidate.Keywords);

    private async Task<MemoryItem> ActivateAsync(string text, MemoryKind kind, params string[] keywords)
    {
        var result = await Store().ActivateItemAsync(Command(text, kind, keywords), CancellationToken.None);
        result.Outcome.ShouldBe(MemoryOutcome.Done);
        return result.Item!;
    }

    private async Task<int> FillAlwaysOnAsync()
    {
        var stored = 0;
        while ((await Store().ActivateItemAsync(Command($"{stored:D3} " + new string('y', 290)), CancellationToken.None)).Outcome == MemoryOutcome.Done)
        {
            stored++;
        }

        return stored;
    }

    private static async Task<MemoryItem> ReadItemAsync(Guid id)
    {
        await using var context = TestDatabase.CreateContext();
        return await context.Set<MemoryItem>().SingleAsync(row => row.Id == id);
    }

    private async Task<MemoryCandidate> AddCandidateAsync(
        string text, Guid? replaces = null, MemoryCandidateOrigin origin = MemoryCandidateOrigin.Proposed, Guid? offeredIn = null, Guid? from = null,
        MemoryKind kind = MemoryKind.Preference, params string[] keywords) =>
        (await Store().AddCandidateAsync(
            new MemoryCandidate
            {
                Id = Guid.NewGuid(), OwnerId = Owner, Kind = kind, ProposedText = text, OriginQuote = "original " + text,
                Origin = origin, ConversationId = from ?? Guid.NewGuid(), Status = MemoryCandidateStatus.Waiting, ReplacesItemId = replaces,
                OfferedInConversation = offeredIn, CreatedUtc = _clock.Now.UtcDateTime,
                ExpiresUtc = _clock.Now.UtcDateTime.AddDays(MemoryLimits.CandidateExpiryDays), Keywords = keywords.ToList(),
            },
            CancellationToken.None))!;

    private static async Task<T> Single<T>() where T : class
    {
        await using var context = TestDatabase.CreateContext();
        return await context.Set<T>().SingleAsync();
    }
}
