// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CogiArt.Common.Api.Core;
using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Ratio.Tests.Orchestration;

/// <summary>
/// The list of the owner's conversations that are still in memory and not closed (<c>GET api/conversations</c>): what each card can
/// say (real states only), that a waiting or working conversation is never left out, that a closed or foreign one is never brought
/// back, and that reading the list keeps nothing alive longer. Scripted model and fake app only.
/// </summary>
[TestFixture]
[NonParallelizable]
public class ConversationListApiTests
{
    private const string ListPath = "/api/conversations";
    private const string ClosePath = "/api/runs/current/close";
    private static readonly TimeSpan BlockLimit = TimeSpan.FromSeconds(20);

    [Test]
    public async Task No_conversation_answers_an_empty_list_with_the_kept_minutes_and_no_store()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);

        var response = await bed.Client.GetAsync(ListPath);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Headers.CacheControl!.NoStore.ShouldBeTrue();
        var body = await BodyAsync(response);
        body.GetProperty("conversations").GetArrayLength().ShouldBe(0);
        body.GetProperty("keptMinutes").GetInt32().ShouldBeGreaterThan(0);
    }

    [Test]
    public async Task A_conversation_carries_its_runs_title_answer_and_state()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text("The first answer."));
        var first = await RunAsync(bed, "What came in today?");
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text("Two messages came in.\nMore detail."));
        var second = await RunAsync(bed, "And now?", first);

        var only = (await ConversationsAsync(bed)).ShouldHaveSingleItem();

        only.GetProperty("id").GetGuid().ShouldBe(first);
        only.GetProperty("runIds").EnumerateArray().Select(id => id.GetGuid()).ShouldBe([first, second]);
        only.GetProperty("current").GetBoolean().ShouldBeTrue();
        only.GetProperty("status").GetString().ShouldBe(nameof(OrchestrationRunStatus.Answered));
        only.GetProperty("title").GetString().ShouldBe("What came in today?");
        only.GetProperty("answer").GetString().ShouldBe("Two messages came in.");
        only.GetProperty("searchText").GetString()!.ShouldContain("The first answer.");
        only.GetProperty("asksToWrite").GetBoolean().ShouldBeFalse();
        only.GetProperty("waitingApp").ValueKind.ShouldBe(JsonValueKind.Null);
        only.GetProperty("decideByUtc").ValueKind.ShouldBe(JsonValueKind.Null);
        only.GetProperty("startedUtc").GetDateTime().ShouldBeGreaterThan(DateTime.UtcNow.AddMinutes(-5));
    }

    [Test]
    public async Task A_waiting_conversation_names_the_app_and_the_time_to_decide_and_stays_an_order_once_decided()
    {
        await using var bed = await OrchestrationTestBed.StartAsync();
        var (runId, pendingId) = await WaitingRunAsync(bed);

        var waiting = (await ConversationsAsync(bed)).ShouldHaveSingleItem();
        waiting.GetProperty("status").GetString().ShouldBe(nameof(OrchestrationRunStatus.AwaitingConfirmation));
        waiting.GetProperty("asksToWrite").GetBoolean().ShouldBeTrue();
        waiting.GetProperty("waitingApp").GetString().ShouldNotBeNullOrEmpty();
        waiting.GetProperty("decideByUtc").ValueKind.ShouldBe(JsonValueKind.String);

        (await bed.DecideAsync(runId, pendingId, "Decline")).StatusCode.ShouldBe(HttpStatusCode.OK);
        await bed.SettledAsync(await bed.ReadAsync(runId));

        var done = (await ConversationsAsync(bed)).ShouldHaveSingleItem();
        done.GetProperty("asksToWrite").GetBoolean().ShouldBeTrue();
        done.GetProperty("waitingApp").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Test]
    public async Task A_working_conversation_is_listed_as_working()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        using var gate = new ManualResetEventSlim();
        bed.Llm.Steps.Enqueue(_ =>
        {
            gate.Wait(BlockLimit);
            return ScriptedLlm.Text("Late");
        });

        try
        {
            var started = await bed.StartRunAsync("Hello");

            (await ConversationsAsync(bed)).ShouldHaveSingleItem()
                .GetProperty("status").GetString().ShouldBe(nameof(OrchestrationRunStatus.Working));
            gate.Set();
            await bed.SettledAsync(started);
        }
        finally
        {
            gate.Set();
        }
    }

    [Test]
    public async Task Unfinished_conversations_come_first_then_the_newest()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        var waiting = AddRun(bed, ownerOffset: 0, waits: true);
        var older = AddRun(bed, ownerOffset: 0);
        var newer = AddRun(bed, ownerOffset: 0);

        var listed = (await ConversationsAsync(bed)).Select(item => item.GetProperty("id").GetGuid()).ToList();

        listed.ShouldBe([waiting.Id, newer.Id, older.Id]);
    }

    [Test]
    public async Task An_unfinished_conversation_is_always_the_current_one()
    {
        await using var bed = await OrchestrationTestBed.StartAsync();
        var older = await RunAsync(bed, "Older");
        var (waiting, _) = await WaitingRunAsync(bed);

        var refused = await bed.Client.PostAsJsonAsync("/api/runs", new { message = "Back to it", continueRunId = older });

        refused.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var listed = await ConversationsAsync(bed);
        listed[0].GetProperty("id").GetGuid().ShouldBe(waiting);
        listed[0].GetProperty("current").GetBoolean().ShouldBeTrue();
        listed[1].GetProperty("current").GetBoolean().ShouldBeFalse();
    }

    [Test]
    public async Task A_closed_conversation_is_not_brought_back()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        var kept = await RunAsync(bed, "Kept");
        var closed = await RunAsync(bed, "Closed");

        (await bed.Client.PostAsJsonAsync(ClosePath, new { runIds = new[] { closed } })).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var only = (await ConversationsAsync(bed)).ShouldHaveSingleItem();
        only.GetProperty("id").GetGuid().ShouldBe(kept);
        only.GetProperty("current").GetBoolean().ShouldBeFalse();
    }

    [Test]
    public async Task The_conversations_of_another_owner_are_not_listed()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        AddRun(bed, ownerOffset: 1, waits: true);

        (await ConversationsAsync(bed)).ShouldBeEmpty();
    }

    [Test]
    public async Task Reading_the_list_keeps_no_run_alive_longer()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        var run = AddRun(bed, ownerOffset: 0);
        var before = run.TouchedUtc;

        await ConversationsAsync(bed);

        run.TouchedUtc.ShouldBe(before);
    }

    [Test]
    public async Task A_recovery_session_is_given_only_the_current_conversation()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        await RunAsync(bed, "Older");
        var current = await RunAsync(bed, "Current");
        await using (var context = TestDatabase.CreateContext())
        {
            await context.Database.ExecuteSqlRawAsync("UPDATE owner_session SET recovery_restricted = TRUE");
        }

        (await ConversationsAsync(bed)).ShouldHaveSingleItem().GetProperty("id").GetGuid().ShouldBe(current);
    }

    private static OrchestrationRunState AddRun(OrchestrationTestBed bed, int ownerOffset, bool waits = false)
    {
        using var scope = bed.Factory.Services.CreateScope();
        var ownerId = scope.ServiceProvider.GetRequiredService<ICurrentOwnerId>().Value + ownerOffset;
        var now = bed.Factory.Services.GetRequiredService<TimeProvider>().GetUtcNow().UtcDateTime;
        var runId = Guid.NewGuid();
        var run = new OrchestrationRunState(runId, ownerId, runId, [], now);
        if (waits)
        {
            run.Await();
        }
        else
        {
            run.Answer("Done");
        }

        bed.Factory.Services.GetRequiredService<OrchestrationRunStore>().Add(run);
        return run;
    }

    private static async Task<Guid> RunAsync(OrchestrationTestBed bed, string message, Guid? continueRunId = null) =>
        (await bed.RunAsync(message, continueRunId)).GetProperty("id").GetGuid();

    private static async Task<(Guid RunId, Guid PendingId)> WaitingRunAsync(OrchestrationTestBed bed)
    {
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(OrchestrationTestBed.Key(FakeAppPeer.CreateDraftTool), new { text = "x" }));
        var run = await bed.RunAsync("Draft");
        return (run.GetProperty("id").GetGuid(), run.GetProperty("pending").EnumerateArray().Single().GetProperty("id").GetGuid());
    }

    private static async Task<JsonElement> BodyAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;

    private static async Task<List<JsonElement>> ConversationsAsync(OrchestrationTestBed bed)
    {
        var response = await bed.Client.GetAsync(ListPath);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return (await BodyAsync(response)).GetProperty("conversations").EnumerateArray().ToList();
    }
}
