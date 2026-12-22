// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CogiArt.Common.Api.Core;
using CogiArt.Ratio.Api.Application.Orchestration;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Ratio.Tests.Orchestration;

/// <summary>
/// While a run of the owner waits for a confirmation card, a new request is refused with its own problem code and the waiting run's id:
/// what releases the refusal (decline, cancel, new conversation, an expired card), that it is not the "busy" refusal, and that
/// concurrent requests never both get through. Scripted model and fake app only.
/// </summary>
[TestFixture]
[NonParallelizable]
public class ConfirmationLockApiTests
{
    private const string ClosePath = "/api/runs/current/close";
    private const string CurrentPath = "/api/runs/current";
    private const string WaitingCode = "ConfirmationWaiting";
    private const string CodeProperty = "code";
    private const string WaitingRunProperty = "waitingRunId";
    private const string App = "Dictor";
    private const string Tool = "create_draft";
    private const int Parallel = 4;
    private static readonly TimeSpan BlockLimit = TimeSpan.FromSeconds(20);

    [Test]
    public async Task A_new_request_is_refused_while_a_card_waits_and_names_only_the_waiting_run()
    {
        await using var bed = await OrchestrationTestBed.StartAsync();
        var (waiting, pendingId) = await WaitingRunAsync(bed);
        var modelCalls = bed.Llm.Requests.Count;

        var fresh = await PostAsync(bed, "Another thing");
        var followUp = await PostAsync(bed, "Follow-up", waiting);
        var unknownFollowUp = await PostAsync(bed, "Follow-up", Guid.NewGuid());
        var oldShape = await bed.Client.PostAsJsonAsync(OrchestrationTestBed.RunsPath, new { message = "Old shape" });

        foreach (var response in new[] { fresh, followUp, unknownFollowUp, oldShape })
        {
            var problem = await ProblemAsync(response);
            problem.GetProperty(CodeProperty).GetString().ShouldBe(WaitingCode);
            problem.GetProperty(WaitingRunProperty).GetGuid().ShouldBe(waiting);
            problem.ToString().ShouldNotContain("Draft");
        }

        bed.Llm.Requests.Count.ShouldBe(modelCalls);
        (await bed.ReadAsync(waiting)).GetProperty("pending").EnumerateArray().Single().GetProperty("id").GetGuid().ShouldBe(pendingId);
        (await CurrentAsync(bed)).ShouldBe([waiting]);
    }

    [Test]
    public async Task A_working_run_answers_busy_without_the_waiting_code()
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

            var problem = await ProblemAsync(await PostAsync(bed, "Meanwhile"));

            problem.TryGetProperty(CodeProperty, out _).ShouldBeFalse();
            problem.TryGetProperty(WaitingRunProperty, out _).ShouldBeFalse();
            gate.Set();
            await bed.SettledAsync(started);
        }
        finally
        {
            gate.Set();
        }
    }

    [Test]
    public async Task A_request_that_arrives_while_the_run_turns_to_waiting_is_refused()
    {
        await using var bed = await OrchestrationTestBed.StartAsync();
        using var gate = new ManualResetEventSlim();
        bed.Llm.Steps.Enqueue(_ =>
        {
            gate.Wait(BlockLimit);
            return ScriptedLlm.Call(OrchestrationTestBed.Key(FakeAppPeer.CreateDraftTool), new { text = "x" });
        });

        try
        {
            var started = await bed.StartRunAsync("Draft");
            var second = PostAsync(bed, "Meanwhile");
            gate.Set();

            (await second).StatusCode.ShouldBe(HttpStatusCode.Conflict);
            (await bed.SettledAsync(started)).GetProperty("status").GetString().ShouldBe(nameof(OrchestrationRunStatus.AwaitingConfirmation));
        }
        finally
        {
            gate.Set();
        }
    }

    [Test]
    public async Task Of_concurrent_requests_exactly_one_gets_through_when_its_run_waits_for_a_card()
    {
        await using var bed = await OrchestrationTestBed.StartAsync();
        for (var index = 0; index < Parallel; index++)
        {
            bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(OrchestrationTestBed.Key(FakeAppPeer.CreateDraftTool), new { text = "x" }));
        }

        var responses = await Task.WhenAll(Enumerable.Range(0, Parallel).Select(index => PostAsync(bed, "Draft " + index)));

        responses.Count(response => response.StatusCode == HttpStatusCode.OK).ShouldBe(1);
        responses.Count(response => response.StatusCode == HttpStatusCode.Conflict).ShouldBe(Parallel - 1);
    }

    [Test]
    public async Task Declining_the_card_releases()
    {
        await using var bed = await OrchestrationTestBed.StartAsync();
        var (waiting, pendingId) = await WaitingRunAsync(bed);

        await bed.DecideAndSettleAsync(waiting, pendingId, "Decline");

        (await PostAsync(bed, "Next")).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task Cancelling_the_waiting_run_releases()
    {
        await using var bed = await OrchestrationTestBed.StartAsync();
        var (waiting, _) = await WaitingRunAsync(bed);

        (await bed.CancelAsync(waiting)).StatusCode.ShouldBe(HttpStatusCode.OK);

        (await PostAsync(bed, "Next")).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task A_new_conversation_releases()
    {
        await using var bed = await OrchestrationTestBed.StartAsync();
        var (waiting, _) = await WaitingRunAsync(bed);

        (await bed.Client.PostAsJsonAsync(ClosePath, new { runIds = new[] { waiting } })).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await PostAsync(bed, "Next")).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task An_expired_card_releases_and_leaves_its_run_stopped_with_the_notice()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        var expired = AddWaitingRun(bed, TimeSpan.FromSeconds(-1));

        (await PostAsync(bed, "Next")).StatusCode.ShouldBe(HttpStatusCode.OK);

        var view = await bed.ReadAsync(expired.Id);
        view.GetProperty("status").GetString().ShouldBe(nameof(OrchestrationRunStatus.Stopped));
        view.GetProperty("stopReason").GetString().ShouldBe(nameof(OrchestrationStopReason.RunExpired));
        view.GetProperty("pending").GetArrayLength().ShouldBe(0);
        view.GetProperty("callNotices").EnumerateArray().Single().GetProperty("kind").GetString().ShouldBe(nameof(CallNoticeKind.NewConfirmationNeeded));
    }

    [Test]
    public async Task A_read_settles_an_expired_card_and_its_call_can_no_longer_be_confirmed()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        var expired = AddWaitingRun(bed, TimeSpan.FromSeconds(-1));
        var pendingId = expired.View().Pending[0].Id;

        (await bed.ReadAsync(expired.Id)).GetProperty("status").GetString().ShouldBe(nameof(OrchestrationRunStatus.Stopped));
        (await bed.DecideAsync(expired.Id, pendingId, "Approve")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task A_card_that_is_not_yet_expired_keeps_refusing()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        var waiting = AddWaitingRun(bed, TimeSpan.FromMinutes(5));

        var problem = await ProblemAsync(await PostAsync(bed, "Next"));

        problem.GetProperty(WaitingRunProperty).GetGuid().ShouldBe(waiting.Id);
        waiting.Status.ShouldBe(OrchestrationRunStatus.AwaitingConfirmation);
    }

    [Test]
    public async Task The_waiting_card_of_another_owner_refuses_nothing()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        AddWaitingRun(bed, TimeSpan.FromMinutes(5), ownerOffset: 1);

        (await PostAsync(bed, "Hello")).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    private static OrchestrationRunState AddWaitingRun(OrchestrationTestBed bed, TimeSpan lifetime, int ownerOffset = 0)
    {
        using var scope = bed.Factory.Services.CreateScope();
        var ownerId = scope.ServiceProvider.GetRequiredService<ICurrentOwnerId>().Value + ownerOffset;
        var now = bed.Factory.Services.GetRequiredService<TimeProvider>().GetUtcNow().UtcDateTime;
        var runId = Guid.NewGuid();
        var run = new OrchestrationRunState(runId, ownerId, runId, [], now);
        run.AddPending(new PendingConfirmationView(Guid.NewGuid(), App, Tool, null, "{}", now + lifetime));
        run.Await();
        bed.Factory.Services.GetRequiredService<OrchestrationRunStore>().Add(run);
        return run;
    }

    private static Task<HttpResponseMessage> PostAsync(OrchestrationTestBed bed, string message, Guid? continueRunId = null) =>
        bed.Client.PostAsJsonAsync(OrchestrationTestBed.RunsPath, new { segments = new[] { OrchestrationTestBed.Speech(message) }, continueRunId });

    private static async Task<JsonElement> ProblemAsync(HttpResponseMessage response)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.Clone();
    }

    private static async Task<(Guid RunId, Guid PendingId)> WaitingRunAsync(OrchestrationTestBed bed)
    {
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(OrchestrationTestBed.Key(FakeAppPeer.CreateDraftTool), new { text = "x" }));
        var run = await bed.RunAsync("Draft");
        return (run.GetProperty("id").GetGuid(), run.GetProperty("pending").EnumerateArray().Single().GetProperty("id").GetGuid());
    }

    private static async Task<List<Guid>> CurrentAsync(OrchestrationTestBed bed)
    {
        var body = JsonDocument.Parse(await bed.Client.GetStringAsync(CurrentPath)).RootElement;
        return body.GetProperty("runIds").EnumerateArray().Select(id => id.GetGuid()).ToList();
    }
}
