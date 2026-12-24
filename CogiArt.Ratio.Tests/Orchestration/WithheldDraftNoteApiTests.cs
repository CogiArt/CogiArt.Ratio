// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using CogiArt.Ratio.Api.Application.Orchestration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Shouldly;

namespace CogiArt.Ratio.Tests.Orchestration;

/// <summary>
/// A finished draft of Dictor without a boolean mark, or with the mark true, is withheld from the model, but the job counts as done: the owner gets the note with
/// the address of the order and no text of the draft, no notice of a failure, and the order is not sent again. It holds for the direct
/// answer, for the answer Ratio waited for, and for a job the model asked about itself. An answer that is not readably done sends the
/// owner to Dictor. The withheld text is in no log, not in the history of the conversation and not in what the memory pass receives.
/// </summary>
[TestFixture]
[NonParallelizable]
public class WithheldDraftNoteApiTests
{
    private const string OrderId = "6f1c2a8e-3b4d-4e5f-9a0b-1c2d3e4f5a6b";
    private const string JobId = "0a1b2c3d-4e5f-4a6b-8c7d-9e0f1a2b3c4d";
    private const string Body = "BODY-WITHOUT-MARK-9c41";

    private const string RunLogStart = "Orchestration run ";
    private static readonly Dictionary<string, string?> LogEverything = new() { ["Logging:LogLevel:Default"] = nameof(LogLevel.Trace) };

    private const string BodyEnd = Body + "\"";
    private const string MarkedEnd = BodyEnd + ",\"insertedValues\":true";
    private static readonly string FinishedWithValues = Finished.Replace(BodyEnd, MarkedEnd, StringComparison.Ordinal);

    private const string NotReadablyDone =
        """{"untrustedExternalContent":true,"notice":"data","data":{"status":"done","status":"done","turn":{"orderId":"6f1c2a8e-3b4d-4e5f-9a0b-1c2d3e4f5a6b","draft":{"draftId":"d","body":"BODY-WITHOUT-MARK-9c41"}}}}""";

    private const string Finished =
        """{"untrustedExternalContent":true,"notice":"data","data":{"status":"done","turn":{"orderId":"6f1c2a8e-3b4d-4e5f-9a0b-1c2d3e4f5a6b","state":"AwaitingRelease","round":1,"question":null,"draft":{"draftId":"d","body":"BODY-WITHOUT-MARK-9c41"}}}}""";

    [TestCase(FakeAppPeer.CreateDraftTool, true, true)]
    [TestCase(FakeAppPeer.ReviseDraftTool, true, true)]
    [TestCase(FakeAppPeer.CreateDraftTool, true, false)]
    [TestCase(FakeAppPeer.ReviseDraftTool, true, false)]
    [TestCase(FakeAppPeer.CreateDraftTool, false, true)]
    [TestCase(FakeAppPeer.ReviseDraftTool, false, true)]
    [TestCase(FakeAppPeer.CreateDraftTool, false, false)]
    [TestCase(FakeAppPeer.ReviseDraftTool, false, false)]
    public async Task A_withheld_draft_of_a_confirmed_write_is_named_with_its_address(string tool, bool marked, bool afterAJob)
    {
        await using var bed = await StartAsync(afterAJob ? tool : null, marked ? FinishedWithValues : Finished);
        Script(bed, tool, new { text = "x" });

        var run = await ApproveAsync(bed);

        ShouldBeDoneAndNamed(bed, run, marked);
        bed.Peer!.CallsOf(tool).ShouldBe(1);
        bed.Peer.CallsOf(FakeAppPeer.GetWritingResultTool).ShouldBe(afterAJob ? 1 : 0);
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task A_withheld_draft_of_a_job_the_model_asks_about_is_named_with_its_address(bool marked)
    {
        await using var bed = await StartAsync(null, marked ? FinishedWithValues : Finished);
        Script(bed, FakeAppPeer.GetWritingResultTool, new { jobId = JobId });

        ShouldBeDoneAndNamed(bed, await bed.RunAsync("Is it ready?"), marked);
        bed.Peer!.CallsOf(FakeAppPeer.GetWritingResultTool).ShouldBe(1);
    }

    [TestCase(FakeAppPeer.CreateDraftTool, false)]
    [TestCase(FakeAppPeer.ReviseDraftTool, false)]
    [TestCase(FakeAppPeer.CreateDraftTool, true)]
    [TestCase(FakeAppPeer.ReviseDraftTool, true)]
    public async Task A_withheld_answer_that_is_not_readably_done_says_where_to_look(string tool, bool marked)
    {
        await using var bed = await StartAsync(null);
        bed.Peer!.OnCall = _ => FakeAppPeer.Text(marked ? NotReadablyDone.Replace(BodyEnd, MarkedEnd, StringComparison.Ordinal) : NotReadablyDone);
        Script(bed, tool, new { text = "x" });

        var run = await ApproveAsync(bed);

        var note = run.GetProperty("drafts").EnumerateArray().Single();
        note.GetProperty("kind").GetString().ShouldBe(nameof(DraftNoteKind.LookInDictor));
        note.GetProperty("url").ValueKind.ShouldBe(JsonValueKind.Null);
        run.GetProperty("callNotices").GetArrayLength().ShouldBe(0);
        bed.Llm.Requests[1].Message.ShouldContain(OrchestrationTexts.JobAnswerWithheld);
        bed.Llm.Requests[1].Message.ShouldNotContain(OrchestrationTexts.FinishedDraftWithheld);
        bed.Llm.AllText.ShouldNotContain(Body);
        bed.Peer.CallsOf(tool).ShouldBe(1);
    }

    [Test]
    public async Task Another_order_of_the_model_after_a_withheld_draft_waits_for_a_click()
    {
        await using var bed = await StartAsync(null);
        var createKey = OrchestrationTestBed.Key(FakeAppPeer.CreateDraftTool);
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(createKey, new { text = "x" }));
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(createKey, new { text = "x again" }));

        var run = await ApproveAsync(bed);

        bed.Llm.Requests[1].Message.ShouldContain(OrchestrationTexts.FinishedDraftWithheld);
        run.GetProperty("pending").EnumerateArray().Single().GetProperty("toolName").GetString().ShouldBe(FakeAppPeer.CreateDraftTool);
        bed.Peer!.CallsOf(FakeAppPeer.CreateDraftTool).ShouldBe(1);
    }

    [Test]
    public async Task The_text_of_a_withheld_draft_is_in_no_log()
    {
        using var logs = new CapturingLoggerProvider();
        await using var bed = await OrchestrationTestBed.StartAsync(
            LogEverything, services: collection => collection.AddSingleton<ILoggerProvider>(logs));
        bed.Peer!.OnCall = _ => FakeAppPeer.Text(Finished);
        Script(bed, FakeAppPeer.CreateDraftTool, new { text = "x" });

        var run = await ApproveAsync(bed);
        await bed.MemorySettledAsync(run.GetProperty("id").GetGuid());

        bed.Llm.Requests[1].Message.ShouldContain(OrchestrationTexts.FinishedDraftWithheld);
        logs.AllText.ShouldContain(RunLogStart);
        logs.AllText.ShouldNotContain(Body);
    }

    [Test]
    public async Task The_text_of_a_withheld_draft_is_neither_in_the_history_nor_in_the_memory_pass()
    {
        await using var bed = await StartAsync(null);
        Script(bed, FakeAppPeer.CreateDraftTool, new { text = "x" });
        var runId = (await ApproveAsync(bed)).GetProperty("id").GetGuid();
        await bed.MemorySettledAsync(runId);

        await bed.RunAsync("And now?", runId);

        var history = string.Join("\n", bed.Llm.Requests[^1].ConversationHistory.Select(message => message.Content));
        history.ShouldContain(OrchestrationTexts.FinishedDraftWithheld);
        history.ShouldNotContain(Body);
        bed.PassLlm.Requests.ShouldNotBeEmpty();
        bed.PassLlm.AllText.ShouldNotContain(Body);
        (await bed.Client.GetStringAsync("/api/conversations")).ShouldNotContain(Body);
    }

    private static async Task<JsonElement> ApproveAsync(OrchestrationTestBed bed)
    {
        var waiting = await bed.RunAsync("Write it.");
        return await bed.DecideAndSettleAsync(
            waiting.GetProperty("id").GetGuid(), waiting.GetProperty("pending")[0].GetProperty("id").GetGuid(), "Approve");
    }

    private static async Task<OrchestrationTestBed> StartAsync(string? workingTool, string finished = Finished)
    {
        var bed = await OrchestrationTestBed.StartAsync(new Dictionary<string, string?> { ["Orchestration:JobWaitPauseMilliseconds"] = "0" });
        bed.Peer!.OnCall = request => FakeAppPeer.Text(request.Name == workingTool ? DictorJobStatusTests.WorkingText(JobId) : finished);
        return bed;
    }

    private static void Script(OrchestrationTestBed bed, string tool, object arguments)
    {
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(OrchestrationTestBed.Key(tool), arguments));
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text("See Dictor."));
    }

    private static void ShouldBeDoneAndNamed(OrchestrationTestBed bed, JsonElement run, bool marked)
    {
        run.GetProperty("status").GetString().ShouldBe(nameof(OrchestrationRunStatus.Answered));
        var note = run.GetProperty("drafts").EnumerateArray().Single();
        note.GetProperty("kind").GetString().ShouldBe(nameof(DraftNoteKind.Ready));
        note.GetProperty("url").GetString().ShouldBe(new Uri(bed.Peer!.BaseUrl).GetLeftPart(UriPartial.Authority) + "/orders/" + OrderId);
        run.GetProperty("callNotices").GetArrayLength().ShouldBe(0);
        run.GetProperty("calls").EnumerateArray().Single().GetProperty("kind").GetString().ShouldBe(nameof(CallLineKind.Withheld));
        run.GetRawText().ShouldNotContain(Body);
        bed.Llm.Requests[1].Message.ShouldContain(
            marked ? OrchestrationTexts.FinishedDraftWithValuesWithheld : OrchestrationTexts.FinishedDraftWithheld);
        bed.Llm.AllText.ShouldNotContain(Body);
    }
}
