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
/// The owner's current conversation (<c>GET api/runs/current</c>) and its close (<c>POST api/runs/current/close</c>): which runs
/// survive a page reload, what a new conversation hides, and that no waiting card is left open out of sight. Scripted model and fake
/// app only.
/// </summary>
[TestFixture]
[NonParallelizable]
public class CurrentConversationApiTests
{
    private const string CurrentPath = "/api/runs/current";
    private const string ClosePath = "/api/runs/current/close";
    private const int Bound = 20;
    private static readonly TimeSpan BlockLimit = TimeSpan.FromSeconds(20);

    [Test]
    public async Task No_run_answers_204_with_no_store()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);

        var response = await bed.Client.GetAsync(CurrentPath);

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        response.Headers.CacheControl!.NoStore.ShouldBeTrue();
    }

    [Test]
    public async Task The_newest_conversation_is_returned_oldest_run_first()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        await RunAsync(bed, "Another subject");
        var first = await RunAsync(bed, "One");
        var second = await RunAsync(bed, "Two", first);

        (await CurrentAsync(bed)).ShouldBe([first, second]);
    }

    [Test]
    public async Task A_conversation_with_a_waiting_card_wins_over_a_newer_finished_one_until_it_is_decided()
    {
        await using var bed = await OrchestrationTestBed.StartAsync();
        var (waiting, pendingId) = await WaitingRunAsync(bed);
        var newer = await RunAsync(bed, "Hello");

        (await CurrentAsync(bed)).ShouldBe([waiting]);
        await bed.DecideAndSettleAsync(waiting, pendingId, "Decline");

        (await CurrentAsync(bed)).ShouldBe([newer]);
    }

    [Test]
    public async Task Of_two_waiting_conversations_the_newer_one_comes_first_and_the_older_one_after_it_is_gone()
    {
        await using var bed = await OrchestrationTestBed.StartAsync();
        var (older, _) = await WaitingRunAsync(bed);
        var (newer, _) = await WaitingRunAsync(bed);

        (await CurrentAsync(bed)).ShouldBe([newer]);
        (await CloseAsync(bed, newer)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await CurrentAsync(bed)).ShouldBe([older]);
    }

    [Test]
    public async Task Close_cancels_the_waiting_card_and_current_does_not_bring_the_conversation_back()
    {
        await using var bed = await OrchestrationTestBed.StartAsync();
        await RunAsync(bed, "An older subject");
        var (waiting, pendingId) = await WaitingRunAsync(bed);

        (await CloseAsync(bed, waiting)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await bed.Client.GetAsync(CurrentPath)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var view = await bed.ReadAsync(waiting);
        view.GetProperty("status").GetString().ShouldBe(nameof(OrchestrationRunStatus.Stopped));
        view.GetProperty("stopReason").GetString().ShouldBe(nameof(OrchestrationStopReason.Cancelled));
        view.GetProperty("pending").GetArrayLength().ShouldBe(0);
        (await bed.DecideAsync(waiting, pendingId, "Approve")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        bed.Peer!.CallsOf(FakeAppPeer.CreateDraftTool).ShouldBe(0);
    }

    [Test]
    public async Task Close_leaves_a_newer_conversation_alone()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        var seen = await RunAsync(bed, "One");
        var newer = await RunAsync(bed, "Meanwhile");

        (await CloseAsync(bed, seen)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await CurrentAsync(bed)).ShouldBe([newer]);
    }

    [Test]
    public async Task Close_leaves_a_follow_up_the_client_had_not_seen()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        var seen = await RunAsync(bed, "One");
        var unseen = await RunAsync(bed, "Follow-up", seen);

        (await CloseAsync(bed, seen)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await CurrentAsync(bed)).ShouldBe([unseen]);
    }

    [Test]
    public async Task Close_leaves_an_unnamed_waiting_run_between_the_named_ones_reachable()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        var first = AddRun(bed, ownerOffset: 0, waits: false);
        var unseen = AddRun(bed, ownerOffset: 0, conversationId: first.Id);
        var finished = AddRun(bed, ownerOffset: 0, conversationId: first.Id, waits: false);
        var last = AddRun(bed, ownerOffset: 0, conversationId: first.Id, waits: false);

        (await bed.Client.PostAsJsonAsync(ClosePath, new { runIds = new[] { first.Id, last.Id } })).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        unseen.Status.ShouldBe(OrchestrationRunStatus.AwaitingConfirmation);
        finished.Dismissed.ShouldBeTrue();
        (await CurrentAsync(bed)).ShouldBe([unseen.Id]);
    }

    [Test]
    public async Task Close_is_refused_while_a_run_works_and_changes_nothing()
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
            var runId = started.GetProperty("id").GetGuid();

            (await CloseAsync(bed, runId)).StatusCode.ShouldBe(HttpStatusCode.Conflict);

            (await CurrentAsync(bed)).ShouldBe([runId]);
            gate.Set();
            (await bed.SettledAsync(started)).GetProperty("status").GetString().ShouldBe(nameof(OrchestrationRunStatus.Answered));
        }
        finally
        {
            gate.Set();
        }
    }

    [Test]
    public async Task Close_of_an_unknown_run_answers_404_and_a_body_without_a_run_400()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        var own = await RunAsync(bed, "Hello");

        (await CloseAsync(bed, Guid.NewGuid())).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await bed.Client.PostAsJsonAsync(ClosePath, new { })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        (await CurrentAsync(bed)).ShouldBe([own]);
    }

    [Test]
    public async Task Close_needs_the_request_guard_header()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        var own = await RunAsync(bed, "Hello");
        using var withoutGuard = await bed.SignedInClientWithoutGuardHeaderAsync();

        var response = await withoutGuard.PostAsJsonAsync(ClosePath, new { runIds = new[] { own } });

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await CurrentAsync(bed)).ShouldBe([own]);
    }

    [Test]
    public async Task The_runs_of_another_owner_are_neither_listed_nor_closed()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        var foreign = AddRun(bed, ownerOffset: 1);

        (await bed.Client.GetAsync(CurrentPath)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await CloseAsync(bed, foreign.Id)).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        foreign.Status.ShouldBe(OrchestrationRunStatus.AwaitingConfirmation);
    }

    [Test]
    public async Task The_list_is_bounded_keeps_the_newest_and_never_drops_an_unfinished_run()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        var waiting = AddRun(bed, ownerOffset: 0);
        var later = Enumerable.Range(0, Bound + 1)
            .Select(_ => AddRun(bed, ownerOffset: 0, conversationId: waiting.Id, waits: false).Id)
            .ToList();

        var current = await CurrentAsync(bed);

        current.ShouldBe([waiting.Id, .. later.TakeLast(Bound - 1)]);
    }

    [Test]
    public async Task A_recovery_session_may_read_the_current_conversation_but_not_close_it()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        var own = await RunAsync(bed, "Hello");
        await using (var context = TestDatabase.CreateContext())
        {
            await context.Database.ExecuteSqlRawAsync("UPDATE owner_session SET recovery_restricted = TRUE");
        }

        (await CurrentAsync(bed)).ShouldBe([own]);
        (await CloseAsync(bed, own)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await CurrentAsync(bed)).ShouldBe([own]);
    }

    [Test]
    public async Task Close_naming_the_runs_of_two_conversations_hides_both()
    {
        await using var bed = await OrchestrationTestBed.StartAsync();
        var (waiting, _) = await WaitingRunAsync(bed);
        var newer = await RunAsync(bed, "Hello");

        (await bed.Client.PostAsJsonAsync(ClosePath, new { runIds = new[] { waiting, newer } })).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await bed.Client.GetAsync(CurrentPath)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await bed.ReadAsync(waiting)).GetProperty("pending").GetArrayLength().ShouldBe(0);
    }

    [Test]
    public async Task A_run_view_carries_a_sequence_that_orders_the_runs()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        var first = await RunAsync(bed, "One");
        var second = await RunAsync(bed, "Two", first);

        var older = (await bed.ReadAsync(first)).GetProperty("sequence").GetInt64();

        (await bed.ReadAsync(second)).GetProperty("sequence").GetInt64().ShouldBeGreaterThan(older);
    }

    private static OrchestrationRunState AddRun(OrchestrationTestBed bed, int ownerOffset, Guid? conversationId = null, bool waits = true)
    {
        using var scope = bed.Factory.Services.CreateScope();
        var ownerId = scope.ServiceProvider.GetRequiredService<ICurrentOwnerId>().Value + ownerOffset;
        var now = bed.Factory.Services.GetRequiredService<TimeProvider>().GetUtcNow().UtcDateTime;
        var runId = Guid.NewGuid();
        var run = new OrchestrationRunState(runId, ownerId, conversationId ?? runId, [], now);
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

    private static async Task<List<Guid>> CurrentAsync(OrchestrationTestBed bed)
    {
        var response = await bed.Client.GetAsync(CurrentPath);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Headers.CacheControl!.NoStore.ShouldBeTrue();
        var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        return body.GetProperty("runIds").EnumerateArray().Select(id => id.GetGuid()).ToList();
    }

    private static Task<HttpResponseMessage> CloseAsync(OrchestrationTestBed bed, Guid runId) =>
        bed.Client.PostAsJsonAsync(ClosePath, new { runIds = new[] { runId } });
}
