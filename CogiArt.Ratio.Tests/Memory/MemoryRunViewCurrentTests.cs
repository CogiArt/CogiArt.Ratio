// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CogiArt.Common.Api.AboutMe;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.McpClient;
using CogiArt.Common.Api.McpClient.Service;
using CogiArt.Ratio.Api.Application.AboutMe;
using CogiArt.Ratio.Api.Application.Actions;
using CogiArt.Ratio.Api.Application.Memory;
using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Domain.Memory;
using CogiArt.Ratio.Tests.Orchestration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Shouldly;

namespace CogiArt.Ratio.Tests.Memory;

/// <summary>
/// The memory part of a run read again follows the store: an offered card is listed only while it still waits (accepted, changed,
/// rejected or expired cards are gone), a stored or read item only while it is active (a stored item with its current text), a contradiction
/// hint only while both its items are active; the store reads only the named owner's rows.
/// </summary>
[TestFixture]
[NonParallelizable]
public class MemoryRunViewCurrentTests
{
    private const string Overview = "/api/memory";
    private const int OtherOwnerId = 987654;

    [Test]
    public async Task An_accepted_card_is_no_longer_offered_when_the_run_is_read_again()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        var run = await OfferOneAsync(bed, "Keep answers short.", "Antworte bitte kurz");
        var card = Offered(await bed.ReadAsync(run)).Single();

        (await bed.Client.PostAsJsonAsync($"{Overview}/candidates/{card}/decision", new { decision = "Accept" })).StatusCode.ShouldBe(HttpStatusCode.OK);

        Offered(await bed.ReadAsync(run)).ShouldBeEmpty();
    }

    [Test]
    public async Task A_rejected_card_is_no_longer_offered_when_the_run_is_read_again()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        var run = await OfferOneAsync(bed, "Keep answers short.", "Antworte bitte kurz");
        var card = Offered(await bed.ReadAsync(run)).Single();

        (await bed.Client.PostAsJsonAsync($"{Overview}/candidates/{card}/decision", new { decision = "Reject" })).StatusCode.ShouldBe(HttpStatusCode.OK);

        Offered(await bed.ReadAsync(run)).ShouldBeEmpty();
    }

    [Test]
    public async Task A_card_that_still_waits_stays_offered()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        var run = await OfferOneAsync(bed, "Keep answers short.", "Antworte bitte kurz");

        var first = Offered(await bed.ReadAsync(run));
        var second = Offered(await bed.ReadAsync(run));

        first.Count.ShouldBe(1);
        second.ShouldBe(first);
    }

    [Test]
    public async Task A_withdrawn_stored_item_is_no_longer_listed_and_a_kept_one_shows_its_current_text()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        bed.PassLlm.Steps.Enqueue(_ => ScriptedLlm.Text(Output(Entry("Answer briefly.", "Merk dir: kurz", true), Entry("Use metric units.", "Merk dir: metrisch", true))));
        var started = await bed.RunAsync("Merk dir: kurz. Merk dir: metrisch.");
        var run = Id(started);
        var stored = Stored(await bed.MemorySettledAsync(run));
        stored.Count.ShouldBe(2);

        (await bed.Client.PostAsync($"{Overview}/items/{stored[0].Id}/withdraw", null)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await bed.Client.PutAsJsonAsync($"{Overview}/items/{stored[1].Id}", new { text = "Use metric units only." })).StatusCode.ShouldBe(HttpStatusCode.OK);

        var after = Stored(await bed.ReadAsync(run));
        after.Select(item => item.Id).ShouldBe([stored[1].Id]);
        after.Single().Text.ShouldBe("Use metric units only.");
    }

    [Test]
    public async Task An_item_withdrawn_after_the_run_is_no_longer_listed_as_active_in_it()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        var item = await ActivateAsync(bed, "Address customers formally.");
        var other = await ActivateAsync(bed, "Use metric units.");
        var run = Id(await bed.RunAsync("Write to Mrs Muster"));
        ActiveIds(await bed.ReadAsync(run)).ShouldBe([item, other], ignoreOrder: true);

        (await bed.Client.PostAsync($"{Overview}/items/{item}/withdraw", null)).StatusCode.ShouldBe(HttpStatusCode.OK);

        ActiveIds(await bed.ReadAsync(run)).ShouldBe([other]);
    }

    [Test]
    public async Task A_contradiction_hint_goes_when_the_old_item_is_withdrawn()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        var old = await ActivateAsync(bed, "Address customers formally.");
        bed.PassLlm.Steps.Enqueue(_ => ScriptedLlm.Text(Output(
            "{\"kind\":\"Preference\",\"text\":\"Address customers informally.\",\"quote\":\"Kunden per Du\",\"replacesItemId\":\"" + old + "\",\"command\":true}")));
        var run = Id(await bed.RunAsync("Merk dir: Kunden per Du."));
        (await bed.MemorySettledAsync(run)).GetProperty("memory").GetProperty("mayContradict").GetArrayLength().ShouldBe(1);

        (await bed.Client.PostAsync($"{Overview}/items/{old}/withdraw", null)).StatusCode.ShouldBe(HttpStatusCode.OK);

        var memory = (await bed.ReadAsync(run)).GetProperty("memory");
        memory.GetProperty("mayContradict").GetArrayLength().ShouldBe(0);
        memory.GetProperty("stored").GetArrayLength().ShouldBe(1);
    }

    [Test]
    public async Task A_contradiction_hint_shows_the_old_item_as_it_reads_now()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        var old = await ActivateAsync(bed, "Address customers formally.");
        bed.PassLlm.Steps.Enqueue(_ => ScriptedLlm.Text(Output(
            "{\"kind\":\"Preference\",\"text\":\"Address customers informally.\",\"quote\":\"Kunden per Du\",\"replacesItemId\":\"" + old + "\",\"command\":true}")));
        var run = Id(await bed.RunAsync("Merk dir: Kunden per Du."));
        await bed.MemorySettledAsync(run);

        (await bed.Client.PutAsJsonAsync($"{Overview}/items/{old}", new { text = "Address new customers formally.", textKind = "Speech" }))
            .StatusCode.ShouldBe(HttpStatusCode.OK);

        var hint = (await bed.ReadAsync(run)).GetProperty("memory").GetProperty("mayContradict").EnumerateArray().Single();
        hint.GetProperty("oldText").GetString().ShouldBe("Address new customers formally.");
    }

    [TestCase("withdraw", null, null)]
    [TestCase("edit", "Address new customers formally.", "q")]
    [TestCase("nothing", "Address customers formally.", "q")]
    public async Task A_card_read_again_names_the_entry_it_replaces_only_while_that_entry_is_active_and_as_it_reads_now(
        string meanwhile, string? expectedText, string? expectedQuote)
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        var old = await ActivateAsync(bed, "Address customers formally.");
        bed.PassLlm.Steps.Enqueue(_ => ScriptedLlm.Text(Output(
            "{\"kind\":\"Preference\",\"text\":\"Address customers informally.\",\"quote\":\"Kunden per Du\",\"replacesItemId\":\"" + old + "\",\"command\":false}")));
        var run = Id(await bed.RunAsync("Kunden per Du."));
        await bed.MemorySettledAsync(run);
        await Task.Delay(20);
        if (meanwhile == "withdraw")
        {
            (await bed.Client.PostAsync($"{Overview}/items/{old}/withdraw", null)).StatusCode.ShouldBe(HttpStatusCode.OK);
        }
        else if (meanwhile == "edit")
        {
            (await bed.Client.PutAsJsonAsync($"{Overview}/items/{old}", new { text = "Address new customers formally.", textKind = "Speech" }))
                .StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        var card = (await bed.ReadAsync(run)).GetProperty("memory").GetProperty("offered").EnumerateArray().Single();

        card.GetProperty("replacesItemId").GetGuid().ShouldBe(old);
        card.GetProperty("replacesText").GetString().ShouldBe(expectedText);
        card.GetProperty("replacesQuote").GetString().ShouldBe(expectedQuote);
    }

    [Test]
    public async Task The_store_reads_only_the_named_owners_rows()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        var item = await ActivateAsync(bed, "Address customers formally.");
        await using var scope = bed.Factory.Services.CreateAsyncScope();
        var store = scope.ServiceProvider.GetRequiredService<IMemoryStore>();

        var own = await store.CurrentAsync(SingleOwnerId.OwnerId, [], [item], null, CancellationToken.None);
        var foreign = await store.CurrentAsync(OtherOwnerId, [], [item], null, CancellationToken.None);

        own.ActiveItems.Select(row => row.Id).ShouldBe([item]);
        foreign.ActiveItems.ShouldBeEmpty();
        foreign.WaitingCandidateIds.ShouldBeEmpty();
    }

    private static async Task<Guid> OfferOneAsync(OrchestrationTestBed bed, string text, string quote)
    {
        bed.PassLlm.Steps.Enqueue(_ => ScriptedLlm.Text(Output(Entry(text, quote, false))));
        var run = Id(await bed.RunAsync(quote + "."));
        await bed.MemorySettledAsync(run);
        return run;
    }

    private static async Task<Guid> ActivateAsync(OrchestrationTestBed bed, string text)
    {
        await using var scope = bed.Factory.Services.CreateAsyncScope();
        var result = await scope.ServiceProvider.GetRequiredService<IMemoryStore>().ActivateItemAsync(
            new MemoryActivation(SingleOwnerId.OwnerId, MemoryKind.Rule, text, "q", MemoryItemOrigin.OwnerCommand, null, null, null, []),
            CancellationToken.None);
        return result.Item!.Id;
    }

    [Test]
    public async Task A_discarded_command_next_to_a_stored_one_is_reported_in_the_run_view_and_stays_when_it_is_read_again()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        bed.PassLlm.Steps.Enqueue(_ => ScriptedLlm.Text(Output(Entry("Answer briefly.", "Merk dir: kurz", true), Entry("Never send mail.", "nie senden", true))));
        var run = Id(await bed.RunAsync("Merk dir: kurz."));

        var settled = await bed.MemorySettledAsync(run);

        settled.GetProperty("memory").GetProperty("state").GetString().ShouldBe(nameof(RunMemoryState.Done));
        settled.GetProperty("memory").GetProperty("commandDiscarded").GetBoolean().ShouldBeTrue();
        var stored = Stored(settled).Single();
        (await bed.Client.PostAsync($"{Overview}/items/{stored.Id}/withdraw", null)).StatusCode.ShouldBe(HttpStatusCode.OK);

        var again = await bed.ReadAsync(run);

        Stored(again).ShouldBeEmpty();
        again.GetProperty("memory").GetProperty("commandDiscarded").GetBoolean().ShouldBeTrue();
    }

    [Test]
    public async Task A_run_without_a_discarded_command_reports_none()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        bed.PassLlm.Steps.Enqueue(_ => ScriptedLlm.Text(Output(Entry("Answer briefly.", "Merk dir: kurz", true))));
        var run = Id(await bed.RunAsync("Merk dir: kurz."));

        var settled = await bed.MemorySettledAsync(run);

        settled.GetProperty("memory").GetProperty("commandDiscarded").GetBoolean().ShouldBeFalse();
    }

    [Test]
    public async Task The_decision_route_returns_the_snapshot_of_a_working_run_without_reading_the_store()
    {
        await using var bed = await OrchestrationTestBed.StartAsync();
        var item = await ActivateAsync(bed, "Address customers formally.");
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(OrchestrationTestBed.Key(FakeAppPeer.CreateDraftTool), new { text = "Dear team" }));
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text("The draft is in Dictor."));
        var run = await bed.RunAsync("Draft a letter");
        var runId = Id(run);
        var pendingId = run.GetProperty("pending").EnumerateArray().Single().GetProperty("id").GetGuid();
        ActiveIds(run).ShouldBe([item]);
        (await bed.Client.PostAsync($"{Overview}/items/{item}/withdraw", null)).StatusCode.ShouldBe(HttpStatusCode.OK);

        var response = await bed.DecideAsync(runId, pendingId, "Decline");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var view = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        view.GetProperty("memory").GetProperty("state").GetString().ShouldBeOneOf(nameof(RunMemoryState.None), nameof(RunMemoryState.Pending));
        ActiveIds(view).ShouldBe([item]);
    }
    [Test]
    public async Task The_cancel_route_returns_the_run_view_filtered_like_the_read()
    {
        await using var bed = await OrchestrationTestBed.StartAsync();
        var item = await ActivateAsync(bed, "Address customers formally.");
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(OrchestrationTestBed.Key(FakeAppPeer.CreateDraftTool), new { text = "Dear team" }));
        var run = await bed.RunAsync("Draft a letter");
        var runId = Id(run);
        ActiveIds(run).ShouldBe([item]);
        (await bed.Client.PostAsync($"{Overview}/items/{item}/withdraw", null)).StatusCode.ShouldBe(HttpStatusCode.OK);

        var response = await bed.CancelAsync(runId);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        ActiveIds(JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement).ShouldBeEmpty();
    }
    [Test]
    public async Task A_failed_memory_read_keeps_the_notices_of_the_pass_and_drops_what_cannot_be_checked()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        await ActivateAsync(bed, "Use metric units.");
        bed.PassLlm.Steps.Enqueue(_ => ScriptedLlm.Text(Output(Entry("Answer briefly.", "Merk dir: kurz", true), Entry("Never send mail.", "nie senden", true))));
        var run = Id(await bed.RunAsync("Merk dir: kurz."));
        var settled = await bed.MemorySettledAsync(run);
        Stored(settled).Count.ShouldBe(1);
        ActiveIds(settled).Count.ShouldBe(1);
        settled.GetProperty("memory").GetProperty("commandDiscarded").GetBoolean().ShouldBeTrue();
        await using var scope = bed.Factory.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var logger = new CapturingLogger<OrchestrationService>();
        var service = new OrchestrationService(
            services.GetRequiredService<IKcMcpClientService>(), services.GetRequiredService<ICurrentOwnerId>(),
            services.GetRequiredService<OrchestrationRunStore>(), services.GetRequiredService<OrchestrationRunner>(), new FailingMemoryStore(),
            services.GetRequiredService<McpClientConnectionService>(), services.GetRequiredService<IConversationArchive>(),
            services.GetRequiredService<IAboutMeReader>(), services.GetRequiredService<AboutMeModelReader>(),
            services.GetRequiredService<IOptions<RatioOrchestrationOptions>>(), services.GetRequiredService<TimeProvider>(),
            services.GetRequiredService<IActionRecordArchive>(), services.GetRequiredService<ActionRecorder>(), logger);

        var view = await service.FindAsync(run, 0, true, CancellationToken.None);

        var memory = view.ShouldNotBeNull().Memory;
        memory.State.ShouldBe(RunMemoryState.Unavailable);
        memory.CommandDiscarded.ShouldBeTrue();
        memory.Offered.ShouldBeEmpty();
        memory.Stored.ShouldBeEmpty();
        memory.ActiveItems.ShouldBeEmpty();
        memory.MayContradict.ShouldBeEmpty();
        logger.Entries.ShouldContain(entry => entry.Level == LogLevel.Warning && entry.ExceptionType == typeof(InvalidOperationException));
    }
    [Test]
    public async Task A_run_whose_pass_has_not_finished_is_read_without_touching_the_store()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        await using var scope = bed.Factory.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var owner = services.GetRequiredService<ICurrentOwnerId>();
        var runId = Guid.NewGuid();
        var state = new OrchestrationRunState(runId, owner.Value, runId, [], DateTime.UtcNow);
        state.AddOwnerMessage([new MessageSegment(MessageSegmentKind.Speech, "Merk dir: kurz.")]);
        var item = new ActiveItemView(Guid.NewGuid(), "Address customers formally.", "q", MemoryKind.Rule, []);
        state.Prepare(OrchestrationToolset.Empty, "system", [], [item]);
        state.Answer("Done.");
        services.GetRequiredService<OrchestrationRunStore>().Add(state);
        var logger = new CapturingLogger<OrchestrationService>();
        var service = new OrchestrationService(
            services.GetRequiredService<IKcMcpClientService>(), owner, services.GetRequiredService<OrchestrationRunStore>(),
            services.GetRequiredService<OrchestrationRunner>(), new FailingMemoryStore(),
            services.GetRequiredService<McpClientConnectionService>(), services.GetRequiredService<IConversationArchive>(),
            services.GetRequiredService<IAboutMeReader>(), services.GetRequiredService<AboutMeModelReader>(),
            services.GetRequiredService<IOptions<RatioOrchestrationOptions>>(), services.GetRequiredService<TimeProvider>(),
            services.GetRequiredService<IActionRecordArchive>(), services.GetRequiredService<ActionRecorder>(), logger);

        var view = await service.FindAsync(runId, 0, true, CancellationToken.None);

        var memory = view.ShouldNotBeNull().Memory;
        memory.State.ShouldBe(RunMemoryState.Pending);
        memory.ActiveItems.ShouldBe([item]);
        logger.Entries.ShouldBeEmpty();
    }
    private static Guid Id(JsonElement run) => run.GetProperty("id").GetGuid();

    private static List<Guid> Offered(JsonElement view) =>
        view.GetProperty("memory").GetProperty("offered").EnumerateArray().Select(card => card.GetProperty("id").GetGuid()).ToList();

    private static List<Guid> ActiveIds(JsonElement view) =>
        view.GetProperty("memory").GetProperty("activeItems").EnumerateArray().Select(item => item.GetProperty("id").GetGuid()).ToList();

    private static List<(Guid Id, string Text)> Stored(JsonElement view) =>
        view.GetProperty("memory").GetProperty("stored").EnumerateArray()
            .Select(item => (item.GetProperty("id").GetGuid(), item.GetProperty("text").GetString()!)).ToList();

    private static string Entry(string text, string quote, bool command) =>
        $"{{\"kind\":\"Preference\",\"text\":\"{text}\",\"quote\":\"{quote}\",\"command\":{(command ? "true" : "false")}}}";

    private static string Output(params string[] entries) => "{\"entries\":[" + string.Join(",", entries) + "]}";
}
