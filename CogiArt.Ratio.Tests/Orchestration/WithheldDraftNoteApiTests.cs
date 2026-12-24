// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using CogiArt.Ratio.Api.Application.Orchestration;
using Shouldly;

namespace CogiArt.Ratio.Tests.Orchestration;

/// <summary>
/// A finished draft of Dictor without a boolean mark is withheld from the model, but the job counts as done: the owner gets the note with
/// the address of the order and no text of the draft, no notice of a failure, and the order is not sent again. It holds for the direct
/// answer, for the answer Ratio waited for, and for a job the model asked about itself.
/// </summary>
[TestFixture]
[NonParallelizable]
public class WithheldDraftNoteApiTests
{
    private const string OrderId = "6f1c2a8e-3b4d-4e5f-9a0b-1c2d3e4f5a6b";
    private const string JobId = "0a1b2c3d-4e5f-4a6b-8c7d-9e0f1a2b3c4d";
    private const string Body = "BODY-WITHOUT-MARK-9c41";

    private const string Finished =
        """{"untrustedExternalContent":true,"notice":"data","data":{"status":"done","turn":{"orderId":"6f1c2a8e-3b4d-4e5f-9a0b-1c2d3e4f5a6b","state":"AwaitingRelease","round":1,"question":null,"draft":{"draftId":"d","body":"BODY-WITHOUT-MARK-9c41"}}}}""";

    [TestCase(FakeAppPeer.CreateDraftTool, false)]
    [TestCase(FakeAppPeer.CreateDraftTool, true)]
    [TestCase(FakeAppPeer.ReviseDraftTool, false)]
    [TestCase(FakeAppPeer.ReviseDraftTool, true)]
    public async Task A_withheld_draft_of_a_confirmed_write_is_named_with_its_address(string tool, bool afterAJob)
    {
        await using var bed = await StartAsync(afterAJob ? tool : null);
        Script(bed, tool, new { text = "x" });
        var waiting = await bed.RunAsync("Write it.");

        var run = await bed.DecideAndSettleAsync(
            waiting.GetProperty("id").GetGuid(), waiting.GetProperty("pending")[0].GetProperty("id").GetGuid(), "Approve");

        ShouldBeDoneAndNamed(bed, run);
        bed.Peer!.CallsOf(tool).ShouldBe(1);
        bed.Peer.CallsOf(FakeAppPeer.GetWritingResultTool).ShouldBe(afterAJob ? 1 : 0);
    }

    [Test]
    public async Task A_withheld_draft_of_a_job_the_model_asks_about_is_named_with_its_address()
    {
        await using var bed = await StartAsync(null);
        Script(bed, FakeAppPeer.GetWritingResultTool, new { jobId = JobId });

        ShouldBeDoneAndNamed(bed, await bed.RunAsync("Is it ready?"));
        bed.Peer!.CallsOf(FakeAppPeer.GetWritingResultTool).ShouldBe(1);
    }

    private static async Task<OrchestrationTestBed> StartAsync(string? workingTool)
    {
        var bed = await OrchestrationTestBed.StartAsync(new Dictionary<string, string?> { ["Orchestration:JobWaitPauseMilliseconds"] = "0" });
        bed.Peer!.OnCall = request => FakeAppPeer.Text(request.Name == workingTool ? DictorJobStatusTests.WorkingText(JobId) : Finished);
        return bed;
    }

    private static void Script(OrchestrationTestBed bed, string tool, object arguments)
    {
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(OrchestrationTestBed.Key(tool), arguments));
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text("See Dictor."));
    }

    private static void ShouldBeDoneAndNamed(OrchestrationTestBed bed, JsonElement run)
    {
        run.GetProperty("status").GetString().ShouldBe(nameof(OrchestrationRunStatus.Answered));
        var note = run.GetProperty("drafts").EnumerateArray().Single();
        note.GetProperty("kind").GetString().ShouldBe(nameof(DraftNoteKind.Ready));
        note.GetProperty("url").GetString().ShouldBe(new Uri(bed.Peer!.BaseUrl).GetLeftPart(UriPartial.Authority) + "/orders/" + OrderId);
        run.GetProperty("callNotices").GetArrayLength().ShouldBe(0);
        run.GetProperty("calls").EnumerateArray().Single().GetProperty("kind").GetString().ShouldBe(nameof(CallLineKind.Withheld));
        run.GetRawText().ShouldNotContain(Body);
        bed.Llm.Requests[1].Message.ShouldContain(OrchestrationTexts.FinishedDraftWithheld);
        bed.Llm.AllText.ShouldNotContain(Body);
    }
}
