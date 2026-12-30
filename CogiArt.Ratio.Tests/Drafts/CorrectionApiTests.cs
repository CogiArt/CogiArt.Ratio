// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CogiArt.Common.Api.Llm.Providers;
using CogiArt.Ratio.Api.Domain.Drafts;
using CogiArt.Ratio.Tests.Integration;
using CogiArt.Ratio.Tests.Orchestration;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace CogiArt.Ratio.Tests.Drafts;

/// <summary>
/// The question after a change of a draft over the real run, with a fake Dictor: it comes with the owner's own words, never beside what
/// the memory found in the same message, stores exactly what the owner sent, and nothing without an answer.
/// </summary>
[TestFixture]
[NonParallelizable]
public class CorrectionApiTests
{
    private const string OrderId = "6f1c2a8e-3b4d-4e5f-9a0b-1c2d3e4f5a6b";
    private const string Correction = "No greeting at the end.";
    private const string ModelsWords = "MODEL-WROTE-THIS-77c1";
    private const string Corrections = "/api/memory/corrections/";
    private const string Overview = "/api/memory";

    [Test]
    public async Task After_a_change_the_owners_own_words_are_asked_about()
    {
        await using var bed = await StartAsync();

        var run = await ReviseAsync(bed);

        var question = Question(run);
        question.GetProperty("words").GetString().ShouldBe(Correction);
        question.GetProperty("template").GetString().ShouldBe("Offer");
        run.GetRawText().ShouldNotContain(ModelsWords);
    }

    [Test]
    public async Task A_new_draft_brings_no_question()
    {
        await using var bed = await StartAsync();

        HasQuestion(await WriteAsync(bed, FakeAppPeer.CreateDraftTool, "Write the offer.")).ShouldBeFalse();
    }

    [Test]
    public async Task A_change_of_the_order_the_same_message_started_brings_no_question()
    {
        await using var bed = await StartAsync();
        bed.Llm.Steps.Enqueue(_ => Call(FakeAppPeer.CreateDraftTool));
        bed.Llm.Steps.Enqueue(_ => Call(FakeAppPeer.ReviseDraftTool));
        var run = await bed.RunAsync("Write the offer and shorten it.");
        run = await ApproveAsync(bed, run);
        run = await ApproveAsync(bed, run);

        HasQuestion(await bed.MemorySettledAsync(Id(run))).ShouldBeFalse();
    }

    [Test]
    public async Task A_question_back_from_Dictor_brings_no_question()
    {
        await using var bed = await StartAsync();
        bed.Peer!.OnCall = _ => FakeAppPeer.Text(Answer(asksBack: true));

        HasQuestion(await WriteAsync(bed, FakeAppPeer.ReviseDraftTool, Correction)).ShouldBeFalse();
    }

    [Test]
    public async Task Pasted_words_alone_bring_no_question()
    {
        await using var bed = await StartAsync();
        bed.Llm.Steps.Enqueue(_ => Call(FakeAppPeer.ReviseDraftTool));
        var run = await ApproveAsync(bed, await bed.RunSegmentsAsync([OrchestrationTestBed.Pasted(Correction)]));

        HasQuestion(await bed.MemorySettledAsync(Id(run))).ShouldBeFalse();
    }

    [TestCase("Rule", true)]
    [TestCase("Rule", false)]
    [TestCase("OneOff", false, true)]
    public async Task What_the_memory_found_in_the_same_message_takes_the_place_of_the_question(string kind, bool command, bool asked = false)
    {
        await using var bed = await StartAsync();
        bed.PassLlm.Steps.Enqueue(_ => ScriptedLlm.Text(Entry(kind, command)));

        HasQuestion(await ReviseAsync(bed, newOrder: false)).ShouldBe(asked);
    }

    [Test]
    public async Task What_the_memory_already_knows_brings_neither_a_card_nor_the_question()
    {
        await using var bed = await StartAsync();
        bed.PassLlm.Steps.Enqueue(_ => ScriptedLlm.Text(Entry("Rule", command: true)));
        await bed.MemorySettledAsync(Id(await bed.RunAsync(Correction)));
        bed.PassLlm.Steps.Enqueue(_ => ScriptedLlm.Text(Entry("Rule", command: false)));

        var run = await ReviseAsync(bed, newOrder: false);

        HasQuestion(run).ShouldBeFalse();
        run.GetProperty("memory").GetProperty("offered").GetArrayLength().ShouldBe(0);
    }

    [Test]
    public async Task Yes_stores_exactly_the_sent_text_as_a_rule_and_settles_the_question()
    {
        await using var bed = await StartAsync();
        var run = await ReviseAsync(bed);

        var answer = await AnswerAsync(bed, run, new { answer = "Remember", text = "Offer: no greeting at the end.", textKind = "Speech" });

        answer.StatusCode.ShouldBe(HttpStatusCode.OK);
        var item = (await ItemsAsync(bed)).ShouldHaveSingleItem();
        item.GetProperty("text").GetString().ShouldBe("Offer: no greeting at the end.");
        item.GetProperty("kind").GetString().ShouldBe("Rule");
        item.GetProperty("originQuote").GetString().ShouldBe(Correction);
        HasQuestion(await bed.ReadAsync(Id(run))).ShouldBeFalse();
        (await StepsAsync()).Count(step => step.MadeRule).ShouldBe(1);
        (await AnswerAsync(bed, run, new { answer = "OnlyThisTime" })).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task Changing_a_rule_replaces_its_text()
    {
        await using var bed = await StartAsync();
        await AnswerAsync(bed, await ReviseAsync(bed), new { answer = "Remember", text = "Close politely.", textKind = "Speech" });
        var item = (await ItemsAsync(bed)).ShouldHaveSingleItem().GetProperty("id").GetGuid();
        bed.Peer!.OnCall = _ => FakeAppPeer.Text(Answer(order: Guid.NewGuid().ToString()));
        var run = await ReviseAsync(bed, newOrder: false);

        (await AnswerAsync(bed, run, new { answer = "ChangeRule", itemId = item, text = "Close without a greeting.", textKind = "Speech" }))
            .StatusCode.ShouldBe(HttpStatusCode.OK);

        (await ItemsAsync(bed)).ShouldHaveSingleItem().GetProperty("text").GetString().ShouldBe("Close without a greeting.");
    }

    [Test]
    public async Task Only_this_time_stores_nothing_and_settles_the_question()
    {
        await using var bed = await StartAsync();
        var run = await ReviseAsync(bed);

        (await AnswerAsync(bed, run, new { answer = "OnlyThisTime" })).StatusCode.ShouldBe(HttpStatusCode.OK);

        (await ItemsAsync(bed)).ShouldBeEmpty();
        HasQuestion(await bed.ReadAsync(Id(run))).ShouldBeFalse();
        (await StepsAsync()).ShouldNotContain(step => step.MadeRule);
    }

    [Test]
    public async Task A_refused_text_leaves_the_question_open()
    {
        await using var bed = await StartAsync();
        var run = await ReviseAsync(bed);

        (await AnswerAsync(bed, run, new { answer = "Remember", text = " ", textKind = "Speech" })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        HasQuestion(await bed.ReadAsync(Id(run))).ShouldBeTrue();
    }

    [Test]
    public async Task An_answer_without_its_parts_is_refused()
    {
        await using var bed = await StartAsync();
        var run = await ReviseAsync(bed);

        (await AnswerAsync(bed, run, new { })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await AnswerAsync(bed, run, new { answer = "ChangeRule", text = "x" })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await AnswerAsync(bed, run, new { answer = "Remember", text = "x", itemId = Guid.NewGuid() })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await AnswerAsync(bed, run, new { answer = "ChangeRule", text = "x", itemId = Guid.NewGuid() })).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task The_question_goes_with_the_next_message_and_is_no_rule()
    {
        await using var bed = await StartAsync();
        var run = await ReviseAsync(bed);

        await bed.MemorySettledAsync(Id(await bed.RunAsync("Thanks.", Id(run))));

        HasQuestion(await bed.ReadAsync(Id(run))).ShouldBeFalse();
        (await AnswerAsync(bed, run, new { answer = "Remember", text = "x", textKind = "Speech" })).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await ItemsAsync(bed)).ShouldBeEmpty();
    }

    [Test]
    public async Task A_message_before_the_memory_is_done_does_not_use_the_question_up()
    {
        await using var bed = await StartAsync();
        using var written = new ManualResetEventSlim();
        bed.Llm.Steps.Enqueue(_ => Call(FakeAppPeer.ReviseDraftTool));
        bed.PassLlm.Steps.Enqueue(_ =>
        {
            written.Wait(TimeSpan.FromSeconds(20)).ShouldBeTrue();
            return ScriptedLlm.Text(ScriptedLlm.EmptyPassAnswer);
        });
        var run = await ApproveAsync(bed, await bed.RunAsync(Correction));

        await bed.RunAsync("Thanks.", Id(run));
        written.Set();
        await bed.MemorySettledAsync(Id(run));

        (await StepsAsync()).ShouldHaveSingleItem().AskedUtc.ShouldBeNull();
    }

    [Test]
    public async Task A_draft_after_a_question_of_Dictor_in_the_same_run_leaves_the_next_change_asked_about()
    {
        await using var bed = await StartAsync();
        var calls = 0;
        bed.Peer!.OnCall = _ => FakeAppPeer.Text(Answer(asksBack: Interlocked.Increment(ref calls) == 1));
        bed.Llm.Steps.Enqueue(_ => Call(FakeAppPeer.CreateDraftTool));
        bed.Llm.Steps.Enqueue(_ => Call(FakeAppPeer.ReviseDraftTool));
        var run = await ApproveAsync(bed, await bed.RunAsync("Write the offer for the bakery."));
        run = await bed.MemorySettledAsync(Id(await ApproveAsync(bed, run)));

        HasQuestion(run).ShouldBeFalse();
        HasQuestion(await WriteAsync(bed, FakeAppPeer.ReviseDraftTool, Correction, Id(run))).ShouldBeTrue();
    }

    [Test]
    public async Task Only_one_of_two_answers_at_once_makes_a_rule()
    {
        await using var bed = await StartAsync();
        var run = await ReviseAsync(bed);

        var answers = await Task.WhenAll(new[] { "One.", "Two.", "Three.", "Four." }
            .Select(text => AnswerAsync(bed, run, new { answer = "Remember", text, textKind = "Speech" })));

        answers.Count(answer => answer.StatusCode == HttpStatusCode.OK).ShouldBe(1);
        (await ItemsAsync(bed)).Count.ShouldBe(1);
    }

    [Test]
    public async Task A_pasted_text_is_kept_as_pasted()
    {
        await using var bed = await StartAsync();

        await AnswerAsync(bed, await ReviseAsync(bed), new { answer = "Remember", text = "Pasted.", textKind = "Pasted" });

        (await ItemsAsync(bed)).ShouldHaveSingleItem().GetProperty("origin").GetString().ShouldBe("PastedByCommand");
    }

    private static async Task<OrchestrationTestBed> StartAsync()
    {
        var bed = await OrchestrationTestBed.StartAsync();
        bed.Peer!.OnCall = _ => FakeAppPeer.Text(Answer());
        return bed;
    }

    private static async Task<JsonElement> ReviseAsync(OrchestrationTestBed bed, bool newOrder = true)
    {
        var before = newOrder ? Id(await WriteAsync(bed, FakeAppPeer.CreateDraftTool, "Write the offer.")) : (Guid?)null;
        return await WriteAsync(bed, FakeAppPeer.ReviseDraftTool, Correction, before);
    }

    private static async Task<JsonElement> WriteAsync(OrchestrationTestBed bed, string tool, string message, Guid? before = null)
    {
        bed.Llm.Steps.Enqueue(_ => Call(tool));
        return await bed.MemorySettledAsync(Id(await ApproveAsync(bed, await bed.RunAsync(message, before))));
    }

    private static LLMProviderResponse Call(string tool) =>
        ScriptedLlm.Call(OrchestrationTestBed.Key(tool), new { text = ModelsWords });

    private static Task<JsonElement> ApproveAsync(OrchestrationTestBed bed, JsonElement waiting) =>
        bed.DecideAndSettleAsync(Id(waiting), waiting.GetProperty("pending")[0].GetProperty("id").GetGuid(), "Approve");

    private static Task<HttpResponseMessage> AnswerAsync(OrchestrationTestBed bed, JsonElement run, object body) =>
        bed.Client.PostAsJsonAsync(Corrections + Id(run), body);

    private static async Task<List<JsonElement>> ItemsAsync(OrchestrationTestBed bed) =>
        JsonDocument.Parse(await bed.Client.GetStringAsync(Overview)).RootElement.GetProperty("items").EnumerateArray()
            .Where(item => item.GetProperty("status").GetString() == "Active").Select(item => item.Clone()).ToList();

    private static async Task<List<DraftStep>> StepsAsync()
    {
        await using var context = TestDatabase.CreateContext();
        return await context.Set<DraftStep>().AsNoTracking().ToListAsync();
    }

    private static Guid Id(JsonElement run) => run.GetProperty("id").GetGuid();

    private static JsonElement Question(JsonElement run) => run.GetProperty("memory").GetProperty("correction");

    private static bool HasQuestion(JsonElement run) =>
        run.GetProperty("memory").TryGetProperty("correction", out var question) && question.ValueKind == JsonValueKind.Object;

    private static string Entry(string kind, bool command) =>
        JsonSerializer.Serialize(new { entries = new[] { new { kind, text = Correction, quote = Correction, command } } });

    private static string Answer(bool asksBack = false, string order = OrderId) => JsonSerializer.Serialize(new
    {
        untrustedExternalContent = true,
        notice = "data",
        data = new
        {
            status = "done",
            turn = new
            {
                orderId = order,
                state = "AwaitingRelease",
                round = 1,
                question = asksBack ? "Which customer?" : null,
                draft = asksBack ? null : new { draftId = "d", templateKey = "offer", body = "Dear customer", insertedValues = false },
            },
        },
    });
}
