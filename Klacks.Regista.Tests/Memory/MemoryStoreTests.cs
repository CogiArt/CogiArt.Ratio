// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Regista.Api.Application.Memory;
using Klacks.Regista.Api.Domain.Constants;
using Klacks.Regista.Api.Domain.Memory;
using Klacks.Regista.Api.Infrastructure.Persistence.Memory;
using Klacks.Regista.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace Klacks.Regista.Tests.Memory;

/// <summary>
/// The memory store against <c>regista_test</c>: activation (text cap, duplicate, block cap, from a candidate with accept or change,
/// replacing an item), rejection, lazy expiry of candidates older than 90 days, at most two proposals offered per conversation (the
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

        (await Store().ChangeItemAsync(Owner, second.Item!.Id, "KEEP  answers short.", CancellationToken.None)).ShouldBe(MemoryOutcome.Duplicate);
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
    public async Task A_rejected_candidate_stays_as_rejected_and_shows_in_the_recent_rejections()
    {
        var candidate = await AddCandidateAsync("Always sign with full name.");

        (await Store().RejectCandidateAsync(Owner, candidate.Id, CancellationToken.None)).ShouldBe(MemoryOutcome.Done);

        (await Store().RecentRejectionsAsync(Owner, MemoryLimits.PassMaxRejections, CancellationToken.None))
            .Select(row => row.ProposedText).ShouldBe(["Always sign with full name."]);
        (await Store().RejectCandidateAsync(Owner, candidate.Id, CancellationToken.None)).ShouldBe(MemoryOutcome.NotFound);
    }

    [Test]
    public async Task The_current_read_leaves_an_overdue_card_out_without_writing_and_the_overview_still_expires_it()
    {
        var candidate = await AddCandidateAsync("Prefer bullet points.");
        _clock.Now = Start.AddDays(MemoryLimits.CandidateExpiryDays + 1);

        var current = await Store().CurrentAsync(Owner, [candidate.Id], [], CancellationToken.None);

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
        await AddCandidateAsync("One.");
        _clock.Now = Start.AddMinutes(1);
        await AddCandidateAsync("Two.");
        _clock.Now = Start.AddMinutes(2);
        await AddCandidateAsync("Three.");
        await AddCandidateAsync("Pasted card.", origin: MemoryCandidateOrigin.PastedByCommand, offeredIn: conversation);

        (await Store().OfferAsync(Owner, conversation, CancellationToken.None)).Select(row => row.ProposedText).ShouldBe(["One.", "Two."]);
        (await Store().OfferAsync(Owner, conversation, CancellationToken.None)).ShouldBeEmpty();
        (await Store().OfferAsync(Owner, Guid.NewGuid(), CancellationToken.None)).Select(row => row.ProposedText).ShouldBe(["Three."]);
    }

    [Test]
    public async Task Deciding_the_offered_proposals_does_not_free_the_conversation_for_more()
    {
        var conversation = Guid.NewGuid();
        await AddCandidateAsync("One.");
        await AddCandidateAsync("Two.");
        await AddCandidateAsync("Three.");
        var offered = await Store().OfferAsync(Owner, conversation, CancellationToken.None);
        offered.Count.ShouldBe(2);
        await using (var db = TestDatabase.CreateContext())
        {
            await db.Set<MemoryCandidate>().Where(candidate => candidate.OfferedInConversation == conversation)
                .ExecuteUpdateAsync(update => update.SetProperty(candidate => candidate.Status, MemoryCandidateStatus.Rejected));
        }

        (await Store().OfferAsync(Owner, conversation, CancellationToken.None)).ShouldBeEmpty();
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
        (await longLived.ChangeItemAsync(Owner, other.Id, "Keep answers very short.", CancellationToken.None)).ShouldBe(MemoryOutcome.Done);
        _clock.Now = _clock.Now.AddMinutes(5);
        (await Store().ChangeItemAsync(Owner, old.Id, "Answer in four sentences.", CancellationToken.None)).ShouldBe(MemoryOutcome.Done);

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
        await Store().ChangeItemAsync(Owner, old.Id, "Answer in four sentences.", CancellationToken.None);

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
        await Store().ChangeItemAsync(Owner, old.Id, "Answer in four sentences.", CancellationToken.None);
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
        await Store().ChangeItemAsync(Owner, other.Id, "Keep answers very short.", CancellationToken.None);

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

        (await Store().ChangeItemAsync(Owner, item.Id, "Keep answers very short.", CancellationToken.None)).ShouldBe(MemoryOutcome.Done);
        (await Store().DeleteItemAsync(Owner, item.Id, CancellationToken.None)).ShouldBe(MemoryOutcome.NotAllowed);
        (await Store().WithdrawItemAsync(Owner, item.Id, CancellationToken.None)).ShouldBe(MemoryOutcome.Done);
        (await Store().ChangeItemAsync(Owner, item.Id, "Again.", CancellationToken.None)).ShouldBe(MemoryOutcome.NotFound);
        (await Store().DeleteItemAsync(Owner, item.Id, CancellationToken.None)).ShouldBe(MemoryOutcome.Done);
        (await Store().DeleteCandidateAsync(Owner, waiting.Id, CancellationToken.None)).ShouldBe(MemoryOutcome.NotAllowed);
        (await Store().DeleteCandidateAsync(Owner, rejected.Id, CancellationToken.None)).ShouldBe(MemoryOutcome.Done);
        (await Store().DeleteItemAsync(2, Guid.NewGuid(), CancellationToken.None)).ShouldBe(MemoryOutcome.NotFound);

        await using var context = TestDatabase.CreateContext();
        (await context.Set<MemoryItem>().CountAsync()).ShouldBe(0);
        (await context.Set<MemoryCandidate>().Select(row => row.Id).ToListAsync()).ShouldBe([waiting.Id]);
    }

    private static async Task AssertCandidateStatusAsync(Guid candidateId, MemoryCandidateStatus status)
    {
        await using var context = TestDatabase.CreateContext();
        (await context.Set<MemoryCandidate>().SingleAsync(row => row.Id == candidateId)).Status.ShouldBe(status);
    }

    private MemoryStore Store() => new(TestDatabase.CreateContext(), _clock, _locks);

    private static MemoryActivation Command(string text) =>
        new(Owner, MemoryKind.Rule, text, "Kunden immer per Sie.", MemoryItemOrigin.OwnerCommand, null, null, null);

    private static MemoryActivation FromCandidate(MemoryCandidate candidate, string text, MemoryCandidateStatus decision) =>
        new(Owner, candidate.Kind, text, candidate.OriginQuote, MemoryItemOrigin.Proposed, candidate.Id, decision, null);

    private async Task<MemoryCandidate> AddCandidateAsync(
        string text, Guid? replaces = null, MemoryCandidateOrigin origin = MemoryCandidateOrigin.Proposed, Guid? offeredIn = null) =>
        (await Store().AddCandidateAsync(
            new MemoryCandidate
            {
                Id = Guid.NewGuid(), OwnerId = Owner, Kind = MemoryKind.Preference, ProposedText = text, OriginQuote = "original " + text,
                Origin = origin, ConversationId = Guid.NewGuid(), Status = MemoryCandidateStatus.Waiting, ReplacesItemId = replaces,
                OfferedInConversation = offeredIn, CreatedUtc = _clock.Now.UtcDateTime,
                ExpiresUtc = _clock.Now.UtcDateTime.AddDays(MemoryLimits.CandidateExpiryDays),
            },
            CancellationToken.None))!;

    private static async Task<T> Single<T>() where T : class
    {
        await using var context = TestDatabase.CreateContext();
        return await context.Set<T>().SingleAsync();
    }
}
