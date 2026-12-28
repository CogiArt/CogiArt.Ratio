// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Domain.Constants;
using ModelContextProtocol.Protocol;
using Shouldly;

namespace CogiArt.Ratio.Tests.Orchestration;

/// <summary>
/// Runs in the background: the start answers at once, the run is read from a message cursor, the owner can cancel a working or a
/// waiting run, a second request while one works is busy; a slow Dictor job (more calls than the library's default budget of ten) is
/// waited for by the loop itself without using the model's tool calls or rounds, up to its wait cap and the run's working time; a cancel
/// or the end of the working time while the loop waits for the job of an approved write leaves the owner the notice that it may have
/// run (found in the end-to-end test against the real Dictor); a connection that is not Dictor by its server name gets no waiting.
/// Fake app and scripted model only.
/// </summary>
[TestFixture]
[NonParallelizable]
public class OrchestrationBackgroundApiTests
{
    private const string StatusProperty = "status";
    private const string DoneMark = "DONE-MARK-4711";
    private const int WorkingAnswers = 12;
    private static readonly Guid JobId = Guid.Parse("0b9a8c7d-6e5f-4a3b-9c2d-1e0f2a3b4c5d");
    private static readonly TimeSpan BlockLimit = TimeSpan.FromSeconds(20);

    [Test]
    public async Task The_start_answers_at_once_and_the_cursor_returns_only_new_messages()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        using var gate = new ManualResetEventSlim();
        bed.Llm.Steps.Enqueue(_ =>
        {
            gate.Wait(BlockLimit);
            return ScriptedLlm.Text("Late answer");
        });

        try
        {
            var started = await bed.StartRunAsync("Hello");

            started.GetProperty(StatusProperty).GetString().ShouldBe(nameof(OrchestrationRunStatus.Working));
            started.GetProperty("messageCount").GetInt32().ShouldBe(1);
            var runId = started.GetProperty("id").GetGuid();
            (await bed.ReadAsync(runId)).GetProperty(StatusProperty).GetString().ShouldBe(nameof(OrchestrationRunStatus.Working));
            (await bed.Client.PostAsJsonAsync(OrchestrationTestBed.RunsPath, new { message = "Again" })).StatusCode.ShouldBe(HttpStatusCode.Conflict);
            gate.Set();

            (await bed.SettledAsync(started)).GetProperty(StatusProperty).GetString().ShouldBe(nameof(OrchestrationRunStatus.Answered));
            var fresh = await bed.ReadAsync(runId, after: 1);
            fresh.GetProperty("messages").EnumerateArray().Select(message => message.GetProperty("text").GetString()).ShouldBe(["Late answer"]);
            fresh.GetProperty("messageCount").GetInt32().ShouldBe(2);
            (await bed.Client.GetAsync($"{OrchestrationTestBed.RunsPath}/{runId}?after=-1")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        }
        finally
        {
            gate.Set();
        }
    }

    [Test]
    public async Task The_owner_cancels_a_working_run()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        using var gate = new ManualResetEventSlim();
        bed.Llm.Steps.Enqueue(_ =>
        {
            gate.Wait(BlockLimit);
            return ScriptedLlm.Text("Too late");
        });

        try
        {
            var started = await bed.StartRunAsync("Hello");
            var cancelled = await bed.CancelAsync(started.GetProperty("id").GetGuid());
            cancelled.StatusCode.ShouldBe(HttpStatusCode.OK);
            gate.Set();

            var run = await bed.SettledAsync(started);
            run.GetProperty(StatusProperty).GetString().ShouldBe(nameof(OrchestrationRunStatus.Stopped));
            run.GetProperty("stopReason").GetString().ShouldBe(nameof(OrchestrationStopReason.Cancelled));
            run.GetProperty("messages").GetArrayLength().ShouldBe(1);
        }
        finally
        {
            gate.Set();
        }
    }

    [Test]
    public async Task The_owner_cancels_a_waiting_run_and_its_call_can_no_longer_be_confirmed()
    {
        await using var bed = await OrchestrationTestBed.StartAsync();
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(OrchestrationTestBed.Key(FakeAppPeer.CreateDraftTool), new { text = "x" }));
        var run = await bed.RunAsync("Draft");
        var runId = run.GetProperty("id").GetGuid();
        var pendingId = run.GetProperty("pending").EnumerateArray().Single().GetProperty("id").GetGuid();

        using var withoutGuard = await bed.SignedInClientWithoutGuardHeaderAsync();
        (await withoutGuard.PostAsync($"{OrchestrationTestBed.RunsPath}/{runId}/cancel", null)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        var cancelled = await bed.CancelAsync(runId);

        cancelled.StatusCode.ShouldBe(HttpStatusCode.OK);
        var view = await bed.ReadAsync(runId);
        view.GetProperty(StatusProperty).GetString().ShouldBe(nameof(OrchestrationRunStatus.Stopped));
        view.GetProperty("stopReason").GetString().ShouldBe(nameof(OrchestrationStopReason.Cancelled));
        view.GetProperty("pending").GetArrayLength().ShouldBe(0);
        (await bed.DecideAsync(runId, pendingId, "Approve")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await bed.CancelAsync(Guid.NewGuid())).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        bed.Peer!.CallsOf(FakeAppPeer.CreateDraftTool).ShouldBe(0);
    }

    [Test]
    public async Task A_slow_Dictor_job_after_approve_is_waited_for_by_the_loop_and_only_its_end_reaches_the_model()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(Settings(("MaxToolCallsPerRun", "1")));
        var waits = 0;
        bed.Peer!.OnCall = request => request.Name switch
        {
            FakeAppPeer.CreateDraftTool => FakeAppPeer.Text(DictorJobStatusTests.WorkingText(JobId.ToString())),
            FakeAppPeer.GetWritingResultTool => SlowJob(Interlocked.Increment(ref waits)),
            _ => FakeAppPeer.Text("ok"),
        };
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(OrchestrationTestBed.Key(FakeAppPeer.CreateDraftTool), new { text = "Dear team" }));
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text("The draft is ready in Dictor."));
        var run = await bed.RunAsync("Draft a letter");
        var pendingId = run.GetProperty("pending").EnumerateArray().Single().GetProperty("id").GetGuid();

        var after = await bed.DecideAndSettleAsync(run.GetProperty("id").GetGuid(), pendingId, "Approve");

        after.GetProperty(StatusProperty).GetString().ShouldBe(nameof(OrchestrationRunStatus.Answered));
        bed.Peer.CallsOf(FakeAppPeer.CreateDraftTool).ShouldBe(1);
        bed.Peer.CallsOf(FakeAppPeer.GetWritingResultTool).ShouldBe(WorkingAnswers);
        bed.Llm.Requests.Count.ShouldBe(2);
        bed.Llm.Requests[1].Message.ShouldContain(DoneMark);
        bed.Llm.Requests[1].Message.ShouldNotContain(DictorJobProtocol.StatusWorking);
    }

    [Test]
    public async Task Job_waits_use_neither_the_model_tool_calls_nor_rounds_and_pass_the_library_default_budget()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(Settings(("MaxToolCallsPerRun", "1"), ("MaxRounds", "2")));
        var calls = 0;
        bed.Peer!.OnCall = _ => SlowJob(Interlocked.Increment(ref calls) - 1);
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(OrchestrationTestBed.Key(FakeAppPeer.GetWritingResultTool), new { jobId = JobId }));
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text("Done."));

        var run = await bed.RunAsync("Wait for my letter");

        run.GetProperty(StatusProperty).GetString().ShouldBe(nameof(OrchestrationRunStatus.Answered));
        bed.Peer.CallsOf(FakeAppPeer.GetWritingResultTool).ShouldBe(WorkingAnswers + 1);
        bed.Llm.Requests.Count.ShouldBe(2);
        bed.Llm.Requests[1].Message.ShouldContain(DoneMark);
        bed.Llm.Requests[1].Message.ShouldNotContain(OrchestrationTexts.ToolBudgetReached);
    }

    [Test]
    public async Task The_wait_cap_gives_the_model_the_job_id_to_ask_again()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(Settings(("MaxJobWaitCalls", "2")));
        bed.Peer!.OnCall = _ => FakeAppPeer.Text(DictorJobStatusTests.WorkingText(JobId.ToString()));
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(OrchestrationTestBed.Key(FakeAppPeer.GetWritingResultTool), new { jobId = JobId }));

        await bed.RunAsync("Wait");

        bed.Peer.CallsOf(FakeAppPeer.GetWritingResultTool).ShouldBe(3);
        bed.Llm.Requests[1].Message.ShouldContain(JobId.ToString());
        bed.Llm.Requests[1].Message.ShouldContain(DictorJobProtocol.StatusWorking);
    }

    [Test]
    public async Task The_working_time_bounds_the_waiting()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(Settings(("MaxRunSeconds", "1"), ("MaxJobWaitCalls", "50")));
        bed.Peer!.OnCall = _ =>
        {
            Thread.Sleep(TimeSpan.FromMilliseconds(300));
            return FakeAppPeer.Text(DictorJobStatusTests.WorkingText(JobId.ToString()));
        };
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(OrchestrationTestBed.Key(FakeAppPeer.GetWritingResultTool), new { jobId = JobId }));

        var run = await bed.RunAsync("Wait long");

        run.GetProperty(StatusProperty).GetString().ShouldBe(nameof(OrchestrationRunStatus.Stopped));
        run.GetProperty("stopReason").GetString().ShouldBe(nameof(OrchestrationStopReason.TimeBudget));
        bed.Peer.CallsOf(FakeAppPeer.GetWritingResultTool).ShouldBeLessThan(10);
        run.GetProperty("callNotices").GetArrayLength().ShouldBe(0);
    }

    [Test]
    public async Task A_cancel_while_the_loop_waits_for_an_approved_write_job_tells_the_owner_it_may_have_run()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(Settings());
        using var gate = new ManualResetEventSlim();
        using var waiting = new SemaphoreSlim(0);
        bed.Peer!.OnCall = request =>
        {
            if (request.Name == FakeAppPeer.GetWritingResultTool)
            {
                waiting.Release();
                gate.Wait(BlockLimit);
            }

            return FakeAppPeer.Text(DictorJobStatusTests.WorkingText(JobId.ToString()));
        };
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(OrchestrationTestBed.Key(FakeAppPeer.CreateDraftTool), new { text = "Dear team" }));
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text("Too late"));
        var run = await bed.RunAsync("Draft a letter");
        var runId = run.GetProperty("id").GetGuid();
        var pendingId = run.GetProperty("pending").EnumerateArray().Single().GetProperty("id").GetGuid();

        try
        {
            (await bed.DecideAsync(runId, pendingId, "Approve")).StatusCode.ShouldBe(HttpStatusCode.OK);
            (await waiting.WaitAsync(BlockLimit)).ShouldBeTrue("the loop never waited for the job");
            (await bed.CancelAsync(runId)).StatusCode.ShouldBe(HttpStatusCode.OK);
            gate.Set();
            var after = await bed.SettledAsync(run);

            after.GetProperty(StatusProperty).GetString().ShouldBe(nameof(OrchestrationRunStatus.Stopped));
            after.GetProperty("stopReason").GetString().ShouldBe(nameof(OrchestrationStopReason.Cancelled));
            NoticesOf(after).ShouldBe([$"{nameof(CallNoticeKind.OutcomeUnknown)}:{FakeAppPeer.CreateDraftTool}"]);
            bed.Llm.Requests.Count.ShouldBe(1);
        }
        finally
        {
            gate.Set();
        }
    }

    [Test]
    public async Task The_working_time_ending_while_the_loop_waits_for_an_approved_write_job_tells_the_owner_it_may_have_run()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(Settings(("MaxRunSeconds", "1"), ("MaxJobWaitCalls", "50")));
        bed.Peer!.OnCall = request =>
        {
            if (request.Name == FakeAppPeer.GetWritingResultTool)
            {
                Thread.Sleep(TimeSpan.FromMilliseconds(300));
            }

            return FakeAppPeer.Text(DictorJobStatusTests.WorkingText(JobId.ToString()));
        };
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(OrchestrationTestBed.Key(FakeAppPeer.CreateDraftTool), new { text = "Dear team" }));
        var run = await bed.RunAsync("Draft a letter");
        var pendingId = run.GetProperty("pending").EnumerateArray().Single().GetProperty("id").GetGuid();

        var after = await bed.DecideAndSettleAsync(run.GetProperty("id").GetGuid(), pendingId, "Approve");

        after.GetProperty(StatusProperty).GetString().ShouldBe(nameof(OrchestrationRunStatus.Stopped));
        after.GetProperty("stopReason").GetString().ShouldBe(nameof(OrchestrationStopReason.TimeBudget));
        NoticesOf(after).ShouldBe([$"{nameof(CallNoticeKind.OutcomeUnknown)}:{FakeAppPeer.CreateDraftTool}"]);
    }

    [Test]
    public async Task A_connection_named_Dictor_with_another_server_name_is_not_Dictor_and_gets_no_waiting()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(peerServerName: "another-app", reachesOutside: true);
        bed.Peer!.OnCall = _ => FakeAppPeer.Text(DictorJobStatusTests.WorkingText(JobId.ToString()));
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(OrchestrationTestBed.Key(FakeAppPeer.GetWritingResultTool), new { jobId = JobId }));
        var waiting = await bed.RunSegmentsAsync([OrchestrationTestBed.Speech("Wait"), OrchestrationTestBed.Pasted("A mail")]);
        var pendingId = waiting.GetProperty("pending").EnumerateArray().Single().GetProperty("id").GetGuid();

        var run = await bed.DecideAndSettleAsync(waiting.GetProperty("id").GetGuid(), pendingId, "Approve");

        bed.Peer.CallsOf(FakeAppPeer.GetWritingResultTool).ShouldBe(1);
        run.GetProperty("notices").EnumerateArray().Select(notice => notice.GetProperty("kind").GetString() + ":" + notice.GetProperty("app").GetString())
            .ShouldContain($"{nameof(ConnectionNoticeKind.NotConnected)}:{RatioKnownApps.Dictor}");
    }

    private static Dictionary<string, string?> Settings(params (string Key, string Value)[] values)
    {
        var settings = new Dictionary<string, string?> { ["Orchestration:JobWaitPauseMilliseconds"] = "0" };
        foreach (var (key, value) in values)
        {
            settings["Orchestration:" + key] = value;
        }

        return settings;
    }

    private static CallToolResult SlowJob(int call)
    {
        Thread.Sleep(TimeSpan.FromMilliseconds(20));
        return call < WorkingAnswers
            ? FakeAppPeer.Text(DictorJobStatusTests.WorkingText(JobId.ToString()))
            : FakeAppPeer.Text(
                "{\"untrustedExternalContent\":true,\"notice\":\"data\",\"data\":{\"status\":\"done\",\"orderId\":\"7\",\"draft\":{\"draftId\":\"d1\",\"body\":\""
                + DoneMark + "\",\"insertedValues\":false}}}");
    }

    private static List<string> NoticesOf(JsonElement run) =>
        run.GetProperty("callNotices").EnumerateArray()
            .Select(notice => notice.GetProperty("kind").GetString() + ":" + notice.GetProperty("tool").GetString())
            .ToList();
}
