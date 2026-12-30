// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using CogiArt.Ratio.Api.Application.Memory;
using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Api.Domain.Memory;
using CogiArt.Ratio.Tests.Integration;
using CogiArt.Ratio.Tests.Orchestration;
using CogiArt.Common.Api.AboutMe;
using CogiArt.Common.Api.AppLink.Linked;
using CogiArt.Common.Api.Llm.Providers;
using Microsoft.Extensions.Logging;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Ratio.Tests.Memory;

/// <summary>
/// With heard text anywhere in the conversation the pass only proposes: a command too becomes a proposal, nothing is stored active,
/// accepted or withdrawn before the owner's click. A command ends visibly in the same run, and a proposal keeps whether its sentence
/// was only heard.
/// </summary>
[TestFixture]
[NonParallelizable]
public class HeardMemoryPassTests
{
    private static readonly Guid Conversation = Guid.NewGuid();

    [TestCase(true)]
    [TestCase(false)]
    public async Task A_heard_command_is_a_proposal_with_the_heard_sentence_and_is_never_active(bool mixed)
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        Script(bed, Entry("Rule", "Keep answers short.", "Merk dir: immer kurz", true));
        var message = mixed
            ? new[] { Speech("Zur Sache."), Heard("Merk dir: immer kurz") }
            : [Heard("Merk dir: immer kurz")];

        var result = await PassAsync(bed, [message]);

        result.Stored.ShouldBeEmpty();
        var card = await CandidateAsync(result.Offered.ShouldHaveSingleItem().Id);
        card.Origin.ShouldBe(MemoryCandidateOrigin.Proposed);
        card.OriginQuote.ShouldBe("Merk dir: immer kurz");
        card.Status.ShouldBe(MemoryCandidateStatus.Waiting);
        (await OverviewAsync(bed)).Counts.Proposed.ShouldBe(1);
        await NoActiveItemAsync();
    }

    [Test]
    public async Task A_typed_command_after_a_heard_message_is_a_card_too()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        Script(bed, Entry("Rule", "Keep answers short.", "Merk dir: immer kurz", true));

        var result = await PassAsync(bed, [[Heard("hallo zusammen")], [Speech("Merk dir: immer kurz")]]);

        result.Stored.ShouldBeEmpty();
        result.Offered.ShouldHaveSingleItem();
        await NoActiveItemAsync();
    }

    [Test]
    public async Task A_typed_command_without_any_heard_text_is_stored_at_once()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        Script(bed, Entry("Rule", "Keep answers short.", "Merk dir: immer kurz", true));

        (await PassAsync(bed, [[Speech("hallo zusammen")], [Speech("Merk dir: immer kurz")]])).Stored.ShouldHaveSingleItem();
    }

    [Test]
    public async Task A_heard_command_offers_the_waiting_proposal_accepts_nothing_and_leaves_its_quote()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        Script(bed, Entry("Rule", "Keep answers short.", "bitte immer kurz", false));
        var waiting = (await PassAsync(bed, [[Speech("Antworte bitte immer kurz.")]])).Offered.ShouldHaveSingleItem();
        Script(bed, Entry("Rule", "Keep answers short.", "ja merk dir das", true));

        var result = await PassAsync(bed, [[Speech("Antworte bitte immer kurz.")], [Heard("ja merk dir das")]]);

        result.Stored.ShouldBeEmpty();
        result.Offered.ShouldHaveSingleItem().Id.ShouldBe(waiting.Id);
        var card = await CandidateAsync(waiting.Id);
        card.Status.ShouldBe(MemoryCandidateStatus.Waiting);
        card.Heard.ShouldBeFalse();
        card.OriginQuote.ShouldBe("bitte immer kurz");
        await CandidateCountAsync(1);
        await NoActiveItemAsync();
    }

    [Test]
    public async Task A_command_offers_the_proposal_that_waits_from_another_conversation()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        var home = Guid.NewGuid();
        Script(bed, Entry("Rule", "Keep answers short.", "bitte immer kurz", false));
        var waiting = (await PassAsync(bed, [[Speech("bitte immer kurz")]], home)).Offered.ShouldHaveSingleItem();
        Script(bed, Entry("Rule", "Keep answers short.", "merk dir: kurz", true));

        var result = await PassAsync(bed, [[Heard("merk dir: kurz")]]);

        result.Offered.ShouldHaveSingleItem().Id.ShouldBe(waiting.Id);
        result.State.ShouldBe(RunMemoryState.Done);
        (await CandidateAsync(waiting.Id)).OfferedInConversation.ShouldBe(home);
        await CandidateCountAsync(1);
    }

    [Test]
    public async Task A_typed_command_offers_the_waiting_heard_card_again_with_its_mark_and_sentence()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        Script(bed, Entry("Rule", "Keep answers short.", "immer kurz sagt er", false));
        var waiting = (await PassAsync(bed, [[Heard("immer kurz sagt er")]])).Offered.ShouldHaveSingleItem();
        Script(bed, Entry("Rule", "Keep answers short.", "merk dir das", true));

        var result = await PassAsync(bed, [[Heard("immer kurz sagt er")], [Speech("merk dir das")]]);

        var offered = result.Offered.ShouldHaveSingleItem();
        (offered.Id, offered.Heard, offered.OriginQuote).ShouldBe((waiting.Id, true, "immer kurz sagt er"));
        var card = await CandidateAsync(waiting.Id);
        (card.Heard, card.OriginQuote).ShouldBe((true, "immer kurz sagt er"));
        await CandidateCountAsync(1);
        await NoActiveItemAsync();
    }

    [Test]
    public async Task A_failed_offer_of_a_waiting_card_ends_as_a_partial_result()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        Script(bed, Entry("Rule", "Keep answers short.", "bitte immer kurz", false));
        await PassAsync(bed, [[Speech("bitte immer kurz")]]);
        Script(bed, Entry("Rule", "Keep answers short.", "merk dir: kurz", true));

        var result = await PassWithFailingOfferAsync(bed, [[Heard("merk dir: kurz")]]);

        result.Incomplete.ShouldBeTrue();
        result.State.ShouldBe(RunMemoryState.Done);
    }

    [Test]
    public async Task A_failed_offer_still_says_that_a_command_could_not_be_noted()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        Script(bed, Entry("Rule", "Keep answers short.", "bitte immer kurz", false));
        var card = (await PassAsync(bed, [[Speech("bitte immer kurz")]])).Offered.ShouldHaveSingleItem();
        await RejectAsync(bed, card.Id);
        Script(bed, Entry("Rule", "Keep answers short.", "merk dir: kurz", true));

        var result = await PassWithFailingOfferAsync(bed, [[Heard("merk dir: kurz")]]);

        result.CommandDiscarded.ShouldBeTrue();
        result.Incomplete.ShouldBeTrue();
    }

    [Test]
    public async Task Asking_again_adds_nothing_for_an_active_text()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        await SeedRuleAsync(bed, "Keep answers short.");

        (await AskAgainAsync(bed, "Keep answers short.")).ShouldBeNull();
        await CandidateCountAsync(0);
    }

    [Test]
    public async Task Asking_again_gives_back_the_card_that_waits_with_that_text()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        var first = await AskAgainAsync(bed, "Keep answers short.");

        (await AskAgainAsync(bed, "keep answers  SHORT.")).ShouldNotBeNull().Id.ShouldBe(first!.Id);
        await CandidateCountAsync(1);
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task A_typed_command_after_a_rejection_brings_a_new_card(bool heardEarlier)
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        Script(bed, Entry("Rule", "Keep answers short.", "bitte immer kurz", false));
        var rejected = (await PassAsync(bed, [[Speech("bitte immer kurz")]])).Offered.ShouldHaveSingleItem();
        await RejectAsync(bed, rejected.Id);
        Script(bed, Entry("Rule", "Keep answers short.", "merk dir: kurz", true));

        var result = await PassAsync(bed, [[heardEarlier ? Heard("hallo zusammen") : Speech("hallo zusammen")], [Speech("merk dir: kurz")]]);

        if (heardEarlier)
        {
            var card = result.Offered.ShouldHaveSingleItem();
            card.Id.ShouldNotBe(rejected.Id);
            card.Heard.ShouldBeFalse();
            await CandidateCountAsync(2);
            await NoActiveItemAsync();
        }
        else
        {
            result.Stored.ShouldHaveSingleItem();
        }
    }

    [TestCase("Keep answers short.")]
    [TestCase("Answer briefly.")]
    public async Task A_heard_command_never_lifts_a_rejection_and_says_so(string text)
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        Script(bed, Entry("Rule", "Keep answers short.", "merk dir: kurz", true));
        var card = (await PassAsync(bed, [[Heard("merk dir: kurz")]])).Offered.ShouldHaveSingleItem();
        await RejectAsync(bed, card.Id);
        Script(bed, Entry("Rule", text, "merk dir: kurz", true));

        var result = await PassAsync(bed, [[Heard("merk dir: kurz")]]);

        result.Offered.ShouldBeEmpty();
        result.State.ShouldBe(RunMemoryState.NotNoted);
        await CandidateCountAsync(1);
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task A_withdrawn_item_comes_back_as_a_card_only_for_typed_words(bool typed)
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        var old = await SeedRuleAsync(bed, "Keep answers short.");
        await WithdrawAsync(bed, old.Id);
        Script(bed, Entry("Rule", "Keep answers short.", "merk dir: kurz", true));

        var result = await PassAsync(bed, [[Heard("hallo zusammen")], [typed ? Speech("merk dir: kurz") : Heard("merk dir: kurz")]]);

        result.Offered.Count.ShouldBe(typed ? 1 : 0);
        result.State.ShouldBe(typed ? RunMemoryState.Done : RunMemoryState.NotNoted);
        (await ItemAsync(old.Id)).Status.ShouldBe(MemoryItemStatus.Withdrawn);
    }

    [Test]
    public async Task A_heard_command_for_an_active_text_stays_silent_as_a_typed_one_does()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        await SeedRuleAsync(bed, "Keep answers short.");
        Script(bed, Entry("Rule", "Keep answers short.", "merk dir: kurz", true));

        var result = await PassAsync(bed, [[Heard("merk dir: kurz")]]);

        result.Offered.ShouldBeEmpty();
        result.Stored.ShouldBeEmpty();
        result.State.ShouldBe(RunMemoryState.Done);
        result.CommandDiscarded.ShouldBeFalse();
        await CandidateCountAsync(0);
    }

    [TestCase("kurze Antworten", "kurze Antworten")]
    [TestCase("ich mag kurze Antworten", "kurze Antworten")]
    public async Task A_proposal_that_rests_on_heard_words_keeps_the_mark(string quote, string heard)
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        Script(bed, Entry("Rule", "Keep answers short.", quote, false));

        var result = await PassAsync(bed, [[Speech("ich mag"), Heard(heard)]]);

        var card = result.Offered.ShouldHaveSingleItem();
        card.Heard.ShouldBeTrue();
        (await CandidateAsync(card.Id)).Heard.ShouldBeTrue();
    }

    [Test]
    public async Task Typed_words_after_heard_ones_make_a_proposal_without_the_mark()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        Script(bed, Entry("Rule", "Keep answers short.", "bitte immer kurz", false));

        var result = await PassAsync(bed, [[Heard("hallo zusammen")], [Speech("bitte immer kurz")]]);

        result.Offered.ShouldHaveSingleItem().Heard.ShouldBeFalse();
    }

    [Test]
    public async Task An_earlier_heard_message_cut_for_length_still_makes_the_pass_only_propose()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        Script(bed, Entry("Rule", "Keep answers short.", "merk dir: kurz", true));

        var result = await PassAsync(bed, [[Heard("ganz am Anfang gehoert")], [Speech(new string('a', MemoryLimits.PassMaxInputChars))], [Speech("merk dir: kurz")]]);

        bed.PassLlm.Requests[^1].Message.ShouldNotContain("ganz am Anfang gehoert");
        result.Stored.ShouldBeEmpty();
        result.Offered.ShouldHaveSingleItem();
        await NoActiveItemAsync();
    }

    [Test]
    public async Task Pasted_text_with_a_heard_command_is_a_pasted_card_without_the_mark()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        Script(bed, "{\"kind\":\"Rule\",\"text\":\"\",\"quote\":\"merk dir das\",\"command\":true,\"pastedMarker\":1}");

        var result = await PassAsync(bed, [[new MessageSegment(MessageSegmentKind.Pasted, "Invoices go to Basalt."), Heard("merk dir das")]]);

        var card = result.Offered.ShouldHaveSingleItem();
        card.Origin.ShouldBe(MemoryCandidateOrigin.PastedByCommand);
        card.Heard.ShouldBeFalse();
        result.Stored.ShouldBeEmpty();
        await NoActiveItemAsync();
    }

    [Test]
    public async Task A_heard_replacement_withdraws_nothing_and_the_card_keeps_the_question()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        var old = await SeedRuleAsync(bed, "Answer at length.");
        Script(bed, Entry("Rule", "Keep answers short.", "merk dir: kurz bitte", true, old.Id));

        var result = await PassAsync(bed, [[Heard("merk dir: kurz bitte")]]);

        (await CandidateAsync(result.Offered.ShouldHaveSingleItem().Id)).ReplacesItemId.ShouldBe(old.Id);
        (await ItemAsync(old.Id)).Status.ShouldBe(MemoryItemStatus.Active);
    }

    [TestCase(2)]
    [TestCase(5)]
    public async Task Past_the_dose_a_commanded_proposal_still_gets_its_card(int earlier)
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        await ProposeAsync(bed, earlier);
        Script(bed, Entry("Rule", "Keep answers short.", "merk dir: kurz", true));

        var result = await PassAsync(bed, [[Heard("merk dir: kurz")]]);

        result.Offered.ShouldHaveSingleItem().ProposedText.ShouldBe("Keep answers short.");
        result.Stored.ShouldBeEmpty();
        result.Dose.ShouldBeNull();
        var current = await CurrentAsync(bed);
        current.UnshownProposals.ShouldBe(earlier - MemoryLimits.OffersPerConversation);
        current.WaitingInConversation.ShouldBe(earlier + 1);
        (await OverviewAsync(bed)).Counts.Proposed.ShouldBe(earlier + 1);
    }

    [Test]
    public async Task A_commanded_proposal_that_waited_without_a_card_gets_one()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        await ProposeAsync(bed, 3);
        Script(bed, Entry("Rule", "Rule number 2.", "merk dir: Regel zwei", true));

        var result = await PassAsync(bed, [[Heard("merk dir: Regel zwei")]]);

        result.Offered.ShouldHaveSingleItem().ProposedText.ShouldBe("Rule number 2.");
        (await CurrentAsync(bed)).UnshownProposals.ShouldBe(0);
        await CandidateCountAsync(3);
    }

    [Test]
    public async Task The_other_proposals_of_the_pass_keep_the_dose()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        Script(bed,
            Entry("Rule", "First plain.", "erstens so", false),
            Entry("Rule", "Second plain.", "zweitens so", false),
            Entry("Rule", "Keep answers short.", "merk dir: kurz", true));

        var result = await PassAsync(bed, [[Heard("erstens so, zweitens so, merk dir: kurz")]]);

        result.Offered.Select(card => card.ProposedText).ShouldBe(["Keep answers short.", "First plain."]);
        result.Dose.ShouldBe(MemoryDose.Normal);
    }

    [Test]
    public async Task A_commanded_fact_that_waits_already_is_offered_again()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        var fact = "{\"kind\":\"Preference\",\"text\":\"Plays chess.\",\"quote\":\"ich spiele Schach\",\"command\":true,\"aboutOwner\":true}";
        Script(bed, fact);
        var first = (await PassAsync(bed, [[Heard("ich spiele Schach")]])).Offered.ShouldHaveSingleItem();
        Script(bed, fact);

        var result = await PassAsync(bed, [[Heard("ich spiele Schach")]]);

        result.Offered.ShouldHaveSingleItem().Id.ShouldBe(first.Id);
        result.State.ShouldBe(RunMemoryState.Done);
        await CandidateCountAsync(1);
    }

    [Test]
    public async Task A_heard_fact_about_the_owner_is_a_proposal()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        Script(bed, "{\"kind\":\"Preference\",\"text\":\"Plays chess.\",\"quote\":\"ich spiele Schach\",\"command\":true,\"aboutOwner\":true}");

        var result = await PassAsync(bed, [[Heard("ich spiele Schach")]]);

        var card = await CandidateAsync(result.Offered.ShouldHaveSingleItem().Id);
        card.Origin.ShouldBe(MemoryCandidateOrigin.Proposed);
        card.Heard.ShouldBeTrue();
        await NoActiveItemAsync();
    }

    private static async Task<MemoryPassResult> PassWithFailingOfferAsync(
        OrchestrationTestBed bed, IReadOnlyList<IReadOnlyList<MessageSegment>> messages)
    {
        await using var scope = bed.Factory.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var pass = new MemoryPass(
            new ActivateThenFailMemoryStore(services.GetRequiredService<IMemoryStore>()), services.GetRequiredService<ILlmProviderFactory>(),
            services.GetRequiredService<TimeProvider>(), services.GetRequiredService<IAboutMeReader>(), services.GetRequiredService<AppLinkPairingService>(),
            services.GetRequiredService<ILogger<MemoryPass>>());
        return await pass.RunAsync(new MemoryPassRequest(SingleOwnerId.OwnerId, Conversation, messages), CancellationToken.None);
    }

    private static async Task<MemoryCandidate?> AskAgainAsync(OrchestrationTestBed bed, string text)
    {
        await using var scope = bed.Factory.Services.CreateAsyncScope();
        var now = DateTime.UtcNow;
        return await scope.ServiceProvider.GetRequiredService<IMemoryStore>().AskAgainAsync(
            new MemoryCandidate
            {
                Id = Guid.NewGuid(), OwnerId = SingleOwnerId.OwnerId, Kind = MemoryKind.Rule, ProposedText = text, OriginQuote = "merk dir",
                Origin = MemoryCandidateOrigin.Proposed, ConversationId = Conversation, Status = MemoryCandidateStatus.Waiting,
                CreatedUtc = now, ExpiresUtc = now.AddDays(MemoryLimits.CandidateExpiryDays),
            },
            CancellationToken.None);
    }

    private static async Task ProposeAsync(OrchestrationTestBed bed, int count)
    {
        for (var index = 0; index < count; index++)
        {
            Script(bed, Entry("Rule", $"Rule number {index}.", $"Regel Nummer {index}", false));
            await PassAsync(bed, [[Speech($"Regel Nummer {index}")]]);
        }
    }

    private static async Task<MemoryCurrent> CurrentAsync(OrchestrationTestBed bed)
    {
        await using var scope = bed.Factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IMemoryStore>().CurrentAsync(SingleOwnerId.OwnerId, [], [], Conversation, CancellationToken.None);
    }

    private static async Task WithdrawAsync(OrchestrationTestBed bed, Guid itemId)
    {
        await using var scope = bed.Factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IMemoryStore>().WithdrawItemAsync(SingleOwnerId.OwnerId, itemId, CancellationToken.None);
    }

    private static async Task CandidateCountAsync(int expected)
    {
        await using var context = TestDatabase.CreateContext();
        (await context.Set<MemoryCandidate>().CountAsync()).ShouldBe(expected);
    }

    private static MessageSegment Speech(string text) => new(MessageSegmentKind.Speech, text);

    private static MessageSegment Heard(string text) => new(MessageSegmentKind.Pasted, text) { Heard = true };

    private static string Entry(string kind, string text, string quote, bool command, Guid? replaces = null) =>
        $"{{\"kind\":\"{kind}\",\"text\":\"{text}\",\"quote\":\"{quote}\",\"replacesItemId\":{(replaces is { } id ? $"\"{id}\"" : "null")},\"command\":{(command ? "true" : "false")}}}";

    private static void Script(OrchestrationTestBed bed, params string[] entries) =>
        bed.PassLlm.Steps.Enqueue(_ => ScriptedLlm.Text("{\"entries\":[" + string.Join(",", entries) + "]}"));

    private static async Task<MemoryPassResult> PassAsync(
        OrchestrationTestBed bed, IReadOnlyList<IReadOnlyList<MessageSegment>> messages, Guid? conversation = null)
    {
        await using var scope = bed.Factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<MemoryPass>()
            .RunAsync(new MemoryPassRequest(SingleOwnerId.OwnerId, conversation ?? Conversation, messages), CancellationToken.None);
    }

    private static async Task<MemoryItem> SeedRuleAsync(OrchestrationTestBed bed, string text)
    {
        await using var scope = bed.Factory.Services.CreateAsyncScope();
        var result = await scope.ServiceProvider.GetRequiredService<IMemoryStore>().ActivateItemAsync(
            new MemoryActivation(SingleOwnerId.OwnerId, MemoryKind.Rule, text, "q", MemoryItemOrigin.OwnerCommand, null, null, null, []),
            CancellationToken.None);
        return result.Item!;
    }

    private static async Task RejectAsync(OrchestrationTestBed bed, Guid candidateId)
    {
        await using var scope = bed.Factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IMemoryStore>().RejectCandidateAsync(SingleOwnerId.OwnerId, candidateId, CancellationToken.None);
    }

    private static async Task<MemoryOverview> OverviewAsync(OrchestrationTestBed bed)
    {
        await using var scope = bed.Factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IMemoryStore>().OverviewAsync(SingleOwnerId.OwnerId, CancellationToken.None);
    }

    private static async Task NoActiveItemAsync()
    {
        await using var context = TestDatabase.CreateContext();
        (await context.Set<MemoryItem>().CountAsync()).ShouldBe(0);
    }

    private static async Task<MemoryItem> ItemAsync(Guid id)
    {
        await using var context = TestDatabase.CreateContext();
        return await context.Set<MemoryItem>().AsNoTracking().SingleAsync(item => item.Id == id);
    }

    private static async Task<MemoryCandidate> CandidateAsync(Guid id)
    {
        await using var context = TestDatabase.CreateContext();
        return await context.Set<MemoryCandidate>().AsNoTracking().SingleAsync(candidate => candidate.Id == id);
    }
}
