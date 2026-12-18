// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Text.Json;
using Klacks.Common.Api.McpClient.Run;
using Klacks.Regista.Api.Application.Orchestration;
using ModelContextProtocol;
using Shouldly;

namespace Klacks.Regista.Tests.Orchestration;

/// <summary>
/// A confirmed write whose outcome the library cannot know (<c>OutcomeUnknown</c>): the call stalls after its request went out, the app
/// answers 500 or a JSON-RPC error that is not a refusal. The model gets only the library's fixed notice (never the app's body or error
/// text), the owner gets a call notice naming the app without any retry, the run goes on, the model's identical write is refused by
/// the library and told to the owner, and a changed write of the same tool waits on a card that warns the earlier one may have run. A JSON-RPC refusal code stays a refusal. The owner's cancel while a confirmed write is in flight:
/// after the request left Regista the call is "may have run", before that "not run, new confirmation needed". Fake Pennino and scripted
/// model only.
/// </summary>
[TestFixture]
[NonParallelizable]
public class OrchestrationOutcomeUnknownApiTests
{
    private const string StatusProperty = "status";
    private const string CallNoticesProperty = "callNotices";
    private const string RpcMessageMark = "PEER-RPC-MESSAGE-7a31";
    private const int ShortCallDeadlineSeconds = 3;
    private static readonly TimeSpan HangGuard = TimeSpan.FromSeconds(20);
    private static readonly string WriteKey = OrchestrationTestBed.Key(FakeAppPeer.CreateDraftTool);
    private static readonly string FixedNotice = McpClientOutcomeUnknownTexts.For(OrchestrationTestBed.ConnectionName);

    [Test]
    public async Task A_write_that_stalls_after_its_request_is_unknown_the_run_goes_on_and_the_identical_write_is_refused()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(callDeadlineSeconds: ShortCallDeadlineSeconds);
        bed.Peer!.StallCalls = true;
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(WriteKey, new { text = "Dear team" }));
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(WriteKey, new { text = "Dear team" }));
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text("Please check Pennino."));
        var (runId, pendingId) = await WaitingWriteAsync(bed);

        var run = await bed.DecideAndSettleAsync(runId, pendingId, "Approve");

        run.GetProperty(StatusProperty).GetString().ShouldBe(nameof(OrchestrationRunStatus.Answered));
        Notices(run).ShouldBe([
            $"{nameof(CallNoticeKind.OutcomeUnknown)}:{OrchestrationTestBed.ConnectionName}:{FakeAppPeer.CreateDraftTool}",
            $"{nameof(CallNoticeKind.RepeatedWriteRefused)}:{OrchestrationTestBed.ConnectionName}:{FakeAppPeer.CreateDraftTool}",
        ]);
        run.GetProperty("pending").GetArrayLength().ShouldBe(0);
        bed.Peer.Methods.Count(method => method == FakeAppPeer.ToolsCallMethod).ShouldBe(1);
        bed.Llm.Requests.Count.ShouldBe(3);
        var unknownResult = ToolResult(bed.Llm.Requests[1].Message);
        unknownResult.GetProperty(ToolResultForModel.OutcomeKey).GetString().ShouldBe(nameof(McpClientCallOutcome.OutcomeUnknown));
        unknownResult.GetProperty(ToolResultForModel.TextKey).GetString().ShouldBe(FixedNotice);
        unknownResult.TryGetProperty(ToolResultForModel.ResultKey, out _).ShouldBeFalse();
        ToolResult(bed.Llm.Requests[2].Message).GetProperty(ToolResultForModel.OutcomeKey).GetString()
            .ShouldBe(nameof(McpClientCallOutcome.RepeatedWriteRefused));
    }

    [Test]
    public async Task A_write_answered_with_500_is_unknown_the_body_never_reaches_the_model_and_a_changed_write_warns_on_its_card()
    {
        await using var bed = await OrchestrationTestBed.StartAsync();
        bed.Peer!.CallStatus = (int)HttpStatusCode.InternalServerError;
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(WriteKey, new { text = "Dear team" }));
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(WriteKey, new { text = "Dear team!" }));
        var (runId, pendingId) = await WaitingWriteAsync(bed);
        (await bed.ReadAsync(runId)).GetProperty("pending").EnumerateArray().Single().GetProperty("earlierCallMayHaveRun").GetBoolean()
            .ShouldBeFalse();

        var run = await bed.DecideAndSettleAsync(runId, pendingId, "Approve");

        run.GetProperty(StatusProperty).GetString().ShouldBe(nameof(OrchestrationRunStatus.AwaitingConfirmation));
        run.GetProperty("pending").EnumerateArray().Single().GetProperty("earlierCallMayHaveRun").GetBoolean().ShouldBeTrue();
        Notices(run).ShouldBe([$"{nameof(CallNoticeKind.OutcomeUnknown)}:{OrchestrationTestBed.ConnectionName}:{FakeAppPeer.CreateDraftTool}"]);
        bed.Peer.CallsOf(FakeAppPeer.CreateDraftTool).ShouldBe(0);
        ToolResult(bed.Llm.Requests[1].Message).GetProperty(ToolResultForModel.TextKey).GetString().ShouldBe(FixedNotice);
        bed.Llm.AllText.ShouldNotContain(FakeAppPeer.ServerErrorBody);
    }

    [TestCase(McpErrorCode.InternalError, nameof(McpClientCallOutcome.OutcomeUnknown), nameof(CallNoticeKind.OutcomeUnknown))]
    [TestCase(McpErrorCode.InvalidParams, nameof(McpClientCallOutcome.ProtocolError), nameof(CallNoticeKind.Refused))]
    public async Task A_json_rpc_error_is_unknown_unless_its_code_is_a_refusal(McpErrorCode code, string modelOutcome, string noticeKind)
    {
        await using var bed = await OrchestrationTestBed.StartAsync();
        bed.Peer!.OnCall = _ => throw new McpProtocolException(RpcMessageMark, code);
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(WriteKey, new { text = "Dear team" }));
        var (runId, pendingId) = await WaitingWriteAsync(bed);

        var run = await bed.DecideAndSettleAsync(runId, pendingId, "Approve");

        run.GetProperty(StatusProperty).GetString().ShouldBe(nameof(OrchestrationRunStatus.Answered));
        Notices(run).ShouldBe([$"{noticeKind}:{OrchestrationTestBed.ConnectionName}:{FakeAppPeer.CreateDraftTool}"]);
        ToolResult(bed.Llm.Requests[1].Message).GetProperty(ToolResultForModel.OutcomeKey).GetString().ShouldBe(modelOutcome);
        bed.Llm.AllText.ShouldNotContain(RpcMessageMark);
    }

    [Test]
    public async Task The_owner_cancels_while_the_confirmed_write_runs_and_sees_may_have_run_not_cancelled_only()
    {
        await using var bed = await OrchestrationTestBed.StartAsync();
        using var toolRunning = new ManualResetEventSlim();
        using var letGo = new ManualResetEventSlim();
        bed.Peer!.OnCall = request =>
        {
            toolRunning.Set();
            letGo.Wait(HangGuard);
            return FakeAppPeer.Text("ok:" + request.Name);
        };
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(WriteKey, new { text = "Dear team" }));
        var (runId, pendingId) = await WaitingWriteAsync(bed);

        try
        {
            var decision = bed.DecideAsync(runId, pendingId, "Approve");
            toolRunning.Wait(HangGuard).ShouldBeTrue("the tool never started");
            (await bed.CancelAsync(runId)).StatusCode.ShouldBe(HttpStatusCode.OK);
            (await decision.WaitAsync(HangGuard)).StatusCode.ShouldBe(HttpStatusCode.OK);

            var run = await bed.SettledAsync(await bed.ReadAsync(runId));

            run.GetProperty(StatusProperty).GetString().ShouldBe(nameof(OrchestrationRunStatus.Stopped));
            run.GetProperty("stopReason").GetString().ShouldBe(nameof(OrchestrationStopReason.Cancelled));
            Notices(run).ShouldBe([$"{nameof(CallNoticeKind.OutcomeUnknown)}:{OrchestrationTestBed.ConnectionName}:{FakeAppPeer.CreateDraftTool}"]);
            bed.Peer.CallsOf(FakeAppPeer.CreateDraftTool).ShouldBe(1);
        }
        finally
        {
            letGo.Set();
        }
    }

    [Test]
    public async Task The_owner_cancels_before_the_confirmed_write_left_Regista_and_sees_that_a_new_confirmation_is_needed()
    {
        await using var bed = await OrchestrationTestBed.StartAsync();
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(WriteKey, new { text = "Dear team" }));
        var (runId, pendingId) = await WaitingWriteAsync(bed);
        bed.Peer!.HoldBeforeCall = true;

        var decision = bed.DecideAsync(runId, pendingId, "Approve");
        await bed.Peer.Held.Task.WaitAsync(HangGuard);
        (await bed.CancelAsync(runId)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await decision.WaitAsync(HangGuard)).StatusCode.ShouldBe(HttpStatusCode.OK);

        var run = await bed.SettledAsync(await bed.ReadAsync(runId));

        run.GetProperty("stopReason").GetString().ShouldBe(nameof(OrchestrationStopReason.Cancelled));
        Notices(run).ShouldBe([$"{nameof(CallNoticeKind.NewConfirmationNeeded)}:{OrchestrationTestBed.ConnectionName}:{FakeAppPeer.CreateDraftTool}"]);
        bed.Peer.Methods.ShouldNotContain(FakeAppPeer.ToolsCallMethod);
        bed.Peer.CallsOf(FakeAppPeer.CreateDraftTool).ShouldBe(0);
        (await bed.DecideAsync(runId, pendingId, "Approve")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    private static async Task<(Guid RunId, Guid PendingId)> WaitingWriteAsync(OrchestrationTestBed bed)
    {
        var run = await bed.RunAsync("Draft a letter");
        run.GetProperty(StatusProperty).GetString().ShouldBe(nameof(OrchestrationRunStatus.AwaitingConfirmation));
        return (run.GetProperty("id").GetGuid(), run.GetProperty("pending").EnumerateArray().Single().GetProperty("id").GetGuid());
    }

    private static List<string> Notices(JsonElement run) =>
        run.GetProperty(CallNoticesProperty).EnumerateArray()
            .Select(notice => $"{notice.GetProperty("kind").GetString()}:{notice.GetProperty("app").GetString()}:{notice.GetProperty("tool").GetString()}")
            .ToList();

    private static JsonElement ToolResult(string message)
    {
        var json = message[(message.IndexOf('\n', StringComparison.Ordinal) + 1)..];
        return JsonDocument.Parse(json).RootElement.EnumerateArray().Single().Clone();
    }
}
