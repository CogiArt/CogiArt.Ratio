// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using CogiArt.Ratio.Api.Application.Memory;
using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Api.Domain.Memory;
using CogiArt.Ratio.Tests.Integration;
using CogiArt.Ratio.Tests.Orchestration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Ratio.Tests.Memory;

/// <summary>
/// With heard text anywhere in the pass input the pass only proposes: a command too becomes an ordinary proposal (dose, duplicate and
/// rejection checks, statistics as for every proposal), nothing is stored active, accepted or withdrawn before the owner's click.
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
    public async Task A_heard_command_never_accepts_a_waiting_proposal_and_adds_no_second_card()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        Script(bed, Entry("Rule", "Keep answers short.", "bitte immer kurz", false));
        var waiting = (await PassAsync(bed, [[Speech("Antworte bitte immer kurz.")]])).Offered.ShouldHaveSingleItem();
        Script(bed, Entry("Rule", "Keep answers short.", "ja merk dir das", true));

        var result = await PassAsync(bed, [[Speech("Antworte bitte immer kurz.")], [Heard("ja merk dir das")]]);

        result.Stored.ShouldBeEmpty();
        (await CandidateAsync(waiting.Id)).Status.ShouldBe(MemoryCandidateStatus.Waiting);
        await CandidateCountAsync(1);
        await NoActiveItemAsync();
    }

    [Test]
    public async Task A_rejected_text_is_not_proposed_again_by_a_heard_command()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        Script(bed, Entry("Rule", "Keep answers short.", "merk dir: kurz", true));
        var card = (await PassAsync(bed, [[Heard("merk dir: kurz")]])).Offered.ShouldHaveSingleItem();
        await RejectAsync(bed, card.Id);
        Script(bed, Entry("Rule", "Keep answers short.", "merk dir: kurz", true));

        (await PassAsync(bed, [[Heard("merk dir: kurz")]])).Offered.ShouldBeEmpty();
        await CandidateCountAsync(1);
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

    [TestCase(2, MemoryDose.Normal)]
    [TestCase(5, MemoryDose.Many)]
    public async Task Past_the_dose_a_heard_command_waits_without_a_card_of_its_own(int earlier, MemoryDose dose)
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        for (var index = 0; index < earlier; index++)
        {
            Script(bed, Entry("Rule", $"Rule number {index}.", $"Regel Nummer {index}", false));
            await PassAsync(bed, [[Speech($"Regel Nummer {index}")]]);
        }

        Script(bed, Entry("Rule", "Keep answers short.", "merk dir: kurz", true));

        var result = await PassAsync(bed, [[Heard("merk dir: kurz")]]);

        result.Offered.ShouldBeEmpty();
        result.Stored.ShouldBeEmpty();
        result.Dose.ShouldBe(dose);
        await CandidateCountAsync(earlier + 1);
    }

    [Test]
    public async Task A_heard_fact_about_the_owner_is_a_proposal()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        Script(bed, "{\"kind\":\"Preference\",\"text\":\"Plays chess.\",\"quote\":\"ich spiele Schach\",\"command\":true,\"aboutOwner\":true}");

        var result = await PassAsync(bed, [[Heard("ich spiele Schach")]]);

        (await CandidateAsync(result.Offered.ShouldHaveSingleItem().Id)).Origin.ShouldBe(MemoryCandidateOrigin.Proposed);
        await NoActiveItemAsync();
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

    private static async Task<MemoryPassResult> PassAsync(OrchestrationTestBed bed, IReadOnlyList<IReadOnlyList<MessageSegment>> messages)
    {
        await using var scope = bed.Factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<MemoryPass>()
            .RunAsync(new MemoryPassRequest(SingleOwnerId.OwnerId, Conversation, messages), CancellationToken.None);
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
