// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.Drafts;
using CogiArt.Ratio.Api.Application.Memory;
using CogiArt.Ratio.Api.Domain.Drafts;
using CogiArt.Ratio.Api.Domain.Memory;
using CogiArt.Ratio.Api.Infrastructure.Persistence.Conversations;
using CogiArt.Ratio.Api.Infrastructure.Persistence.Drafts;
using CogiArt.Ratio.Api.Infrastructure.Persistence.Memory;
using CogiArt.Ratio.Tests.Integration;
using CogiArt.Ratio.Tests.Memory;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace CogiArt.Ratio.Tests.Drafts;

/// <summary>
/// The steps on Dictor's drafts against <c>ratio_test</c>: what counts as written, asked back and changed, when the owner may be asked,
/// and how seldom after three questions without a rule.
/// </summary>
[TestFixture]
[NonParallelizable]
public class DraftStepStoreTests
{
    private const int Owner = 1;
    private const int OtherOwner = 2;
    private static readonly DateTimeOffset Start = new(2026, 12, 20, 10, 0, 0, TimeSpan.Zero);
    private readonly MemoryOwnerLocks _locks = new();
    private ManualClock _clock = null!;
    private long _sequence;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _clock = new ManualClock(Start);
    }

    [Test]
    public async Task A_changed_draft_is_asked_about_once_per_order()
    {
        var order = Guid.NewGuid();
        await StepAsync(order);

        (await ReviseAndAskAsync(order)).ShouldBe(order);
        (await ReviseAndAskAsync(order)).ShouldBeNull();
        (await KindsAsync(order)).ShouldBe([DraftStepKind.Written, DraftStepKind.Revised, DraftStepKind.Revised]);
    }

    [Test]
    public async Task An_order_Ratio_did_not_write_itself_is_asked_about_too() =>
        (await ReviseAndAskAsync(Guid.NewGuid())).ShouldNotBeNull();

    [Test]
    public async Task The_answer_to_a_question_of_Dictor_is_the_first_draft_and_no_change()
    {
        var order = Guid.NewGuid();
        await StepAsync(order, ready: false);

        (await ReviseAndAskAsync(order)).ShouldBeNull();
        (await KindsAsync(order)).ShouldBe([DraftStepKind.AskedBack, DraftStepKind.Written]);
    }

    [Test]
    public async Task The_answer_to_a_question_during_a_change_is_not_asked_about()
    {
        var order = Guid.NewGuid();
        await StepAsync(order);
        await StepAsync(order, revision: true, ready: false);

        (await ReviseAndAskAsync(order)).ShouldBeNull();
    }

    [Test]
    public async Task A_new_draft_alone_is_not_asked_about()
    {
        var run = await StepAsync(Guid.NewGuid());

        (await Store().TryAskAsync(Owner, run.Conversation, run.Id, CancellationToken.None)).ShouldBeNull();
    }

    [Test]
    public async Task The_questions_share_the_two_cards_of_a_conversation()
    {
        var conversation = Guid.NewGuid();
        (await ReviseAndAskAsync(Guid.NewGuid(), conversation)).ShouldNotBeNull();
        (await ReviseAndAskAsync(Guid.NewGuid(), conversation)).ShouldNotBeNull();
        (await ReviseAndAskAsync(Guid.NewGuid(), conversation)).ShouldBeNull();
        (await ReviseAndAskAsync(Guid.NewGuid())).ShouldNotBeNull();
    }

    [Test]
    public async Task A_question_takes_a_card_from_the_memory()
    {
        var conversation = Guid.NewGuid();
        await ReviseAndAskAsync(Guid.NewGuid(), conversation);
        var ids = new List<Guid> { await ProposeAsync(conversation, "One."), await ProposeAsync(conversation, "Two.") };

        var offer = await new MemoryStore(TestDatabase.CreateContext(), _clock, _locks).OfferAsync(Owner, conversation, ids, [], CancellationToken.None);

        offer.Cards.Count.ShouldBe(1);
        offer.Dose.ShouldBe(MemoryDose.Normal);
    }

    [Test]
    public async Task Two_cards_of_the_memory_leave_no_place_for_a_question()
    {
        var conversation = Guid.NewGuid();
        var ids = new List<Guid> { await ProposeAsync(conversation, "One."), await ProposeAsync(conversation, "Two.") };
        var offer = await new MemoryStore(TestDatabase.CreateContext(), _clock, _locks).OfferAsync(Owner, conversation, ids, [], CancellationToken.None);

        offer.Dose.ShouldBeNull();
        (await ReviseAndAskAsync(Guid.NewGuid(), conversation)).ShouldBeNull();
        (await ReviseAndAskAsync(Guid.NewGuid())).ShouldNotBeNull();
    }

    [Test]
    public async Task A_draft_after_a_question_of_Dictor_in_the_same_run_counts_as_written()
    {
        var order = Guid.NewGuid();
        var run = await StepAsync(order, ready: false);
        await Store().SaveAsync(Owner, run.Conversation, run.Id, [new DraftStepSeen(order, false, true, null)], CancellationToken.None);

        (await KindsAsync(order)).ShouldBe([DraftStepKind.Written]);
        (await ReviseAndAskAsync(order)).ShouldBe(order);
    }

    [Test]
    public async Task A_change_during_which_Dictor_asked_back_in_the_same_run_stays_a_change()
    {
        var order = Guid.NewGuid();
        var run = await StepAsync(order, revision: true, ready: false);
        await Store().SaveAsync(Owner, run.Conversation, run.Id, [new DraftStepSeen(order, true, true, null)], CancellationToken.None);

        (await KindsAsync(order)).ShouldBe([DraftStepKind.Revised]);
        (await Store().TryAskAsync(Owner, run.Conversation, run.Id, CancellationToken.None)).ShouldBe(order);
    }

    [Test]
    public async Task After_three_questions_without_a_rule_there_is_one_a_week()
    {
        for (var question = 0; question < 3; question++)
        {
            (await ReviseAndAskAsync(Guid.NewGuid())).ShouldNotBeNull();
        }

        (await ReviseAndAskAsync(Guid.NewGuid())).ShouldBeNull();
        _clock.Now += TimeSpan.FromDays(7) - TimeSpan.FromMinutes(3);
        (await ReviseAndAskAsync(Guid.NewGuid())).ShouldBeNull();
        (await ReviseAndAskAsync(Guid.NewGuid())).ShouldNotBeNull();
        (await ReviseAndAskAsync(Guid.NewGuid())).ShouldBeNull();
    }

    [Test]
    public async Task A_rule_among_the_last_three_keeps_the_questions_coming()
    {
        await ReviseAndAskAsync(Guid.NewGuid());
        await ReviseAndAskAsync(Guid.NewGuid());
        var run = await StepAsync(Guid.NewGuid(), revision: true);
        await Store().TryAskAsync(Owner, run.Conversation, run.Id, CancellationToken.None);
        await Store().MadeRuleAsync(Owner, run.Id, CancellationToken.None);

        (await ReviseAndAskAsync(Guid.NewGuid())).ShouldNotBeNull();
    }

    [Test]
    public async Task The_questions_of_another_owner_do_not_count()
    {
        for (var question = 0; question < 3; question++)
        {
            await ReviseAndAskAsync(Guid.NewGuid(), owner: OtherOwner);
        }

        (await ReviseAndAskAsync(Guid.NewGuid())).ShouldNotBeNull();
    }

    [Test]
    public async Task The_steps_go_with_their_run()
    {
        var run = await StepAsync(Guid.NewGuid());
        await using var context = TestDatabase.CreateContext();

        await context.Set<ConversationRunRow>().Where(row => row.Id == run.Id).ExecuteDeleteAsync();

        (await context.Set<DraftStep>().CountAsync()).ShouldBe(0);
    }

    private DraftStepStore Store() => new(TestDatabase.CreateContext(), _clock, _locks);

    private async Task<Guid?> ReviseAndAskAsync(Guid order, Guid? conversation = null, int owner = Owner)
    {
        var run = await StepAsync(order, revision: true, conversation: conversation, owner: owner);
        return await Store().TryAskAsync(owner, run.Conversation, run.Id, CancellationToken.None);
    }

    private async Task<(Guid Id, Guid Conversation)> StepAsync(
        Guid order, bool revision = false, bool ready = true, Guid? conversation = null, int owner = Owner)
    {
        _clock.Now += TimeSpan.FromMinutes(1);
        var run = new ConversationRunRow
        {
            Id = Guid.NewGuid(),
            OwnerId = owner,
            ConversationId = conversation ?? Guid.NewGuid(),
            Sequence = ++_sequence,
            LastMessageUtc = _clock.Now.UtcDateTime,
            Data = "{}",
        };
        await using var context = TestDatabase.CreateContext();
        context.Add(run);
        await context.SaveChangesAsync();
        await Store().SaveAsync(owner, run.ConversationId, run.Id, [new DraftStepSeen(order, revision, ready, null)], CancellationToken.None);
        return (run.Id, run.ConversationId);
    }

    private async Task<Guid> ProposeAsync(Guid conversation, string text)
    {
        var added = await new MemoryStore(TestDatabase.CreateContext(), _clock, _locks).AddCandidateAsync(
            new MemoryCandidate
            {
                Id = Guid.NewGuid(),
                OwnerId = Owner,
                Kind = MemoryKind.Rule,
                ProposedText = text,
                OriginQuote = text,
                Origin = MemoryCandidateOrigin.Proposed,
                ConversationId = conversation,
                Status = MemoryCandidateStatus.Waiting,
                CreatedUtc = _clock.Now.UtcDateTime,
                ExpiresUtc = _clock.Now.UtcDateTime.AddDays(30),
            },
            CancellationToken.None);
        return added.ShouldNotBeNull().Id;
    }

    private static async Task<List<DraftStepKind>> KindsAsync(Guid order)
    {
        await using var context = TestDatabase.CreateContext();
        return await context.Set<DraftStep>().Where(step => step.OrderId == order).OrderBy(step => step.AtUtc).Select(step => step.Kind).ToListAsync();
    }
}
