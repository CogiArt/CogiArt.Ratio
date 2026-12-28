// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using CogiArt.Common.Api.McpClient.Run;
using CogiArt.Ratio.Api.Application.Orchestration;
using ModelContextProtocol.Protocol;
using Shouldly;

namespace CogiArt.Ratio.Tests.Orchestration;

/// <summary>
/// Three messages after an order was written in Dictor the model still has Ratio's warnings and, where one exists, the order's or the
/// running job's id, and nothing else of the result's frame. Of a withheld draft it has the warning only, never the id.
/// </summary>
[TestFixture]
[NonParallelizable]
public class CarriedOrderApiTests
{
    private const string OrderId = "6f1c2a8e-3b4d-4e5f-9a0b-1c2d3e4f5a6b";
    private const string JobId = "0a1b2c3d-4e5f-4a6b-8c7d-9e0f1a2b3c4d";
    private const string Body = "BODY-OF-THE-LETTER-51c9";
    private const string DraftEnd = Body + "\"";

    private const string Finished =
        """{"untrustedExternalContent":true,"notice":"data","data":{"status":"done","turn":{"orderId":"6f1c2a8e-3b4d-4e5f-9a0b-1c2d3e4f5a6b","state":"AwaitingRelease","round":1,"question":null,"draft":{"draftId":"d","body":"BODY-OF-THE-LETTER-51c9"}}}}""";

    [Test]
    public async Task The_order_id_of_a_finished_draft_is_still_known()
    {
        var finished = Marked("false");
        await using var bed = await OrchestrationTestBed.StartAsync();
        bed.Peer!.OnCall = _ => FakeAppPeer.Text(finished);

        var history = await ThreeMessagesLaterAsync(bed);

        history.ShouldContain(OrderId);
        history.ShouldContain(OrchestrationTexts.OrderKept);
        history.ShouldNotContain(Body);
        history.ShouldNotContain("untrustedExternalContent\":true");
        bed.Llm.Requests[^1].SystemPrompt.ShouldContain(OrchestrationTexts.HistoryCutNote);
    }

    [TestCase(null, OrchestrationTexts.FinishedDraftWithheld)]
    [TestCase("true", OrchestrationTexts.FinishedDraftWithValuesWithheld)]
    public async Task Of_a_withheld_draft_only_the_warning_is_known_and_no_request_ever_held_its_id(string? mark, string warning)
    {
        var finished = Marked(mark);
        await using var bed = await OrchestrationTestBed.StartAsync();
        bed.Peer!.OnCall = _ => FakeAppPeer.Text(finished);

        var history = await ThreeMessagesLaterAsync(bed);

        history.ShouldContain(warning);
        foreach (var request in bed.Llm.Requests)
        {
            var sent = request.SystemPrompt + request.Message + string.Concat(request.ConversationHistory.Select(message => message.Content));
            sent.ShouldNotContain(OrderId);
            sent.ShouldNotContain(Body);
        }
    }

    [Test]
    public async Task A_running_order_is_still_known_with_its_job_and_the_warning()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(
            new Dictionary<string, string?> { ["Orchestration:MaxJobWaitCalls"] = "0" });
        bed.Peer!.OnCall = _ => FakeAppPeer.Text(DictorJobStatusTests.WorkingText(JobId));

        var history = await ThreeMessagesLaterAsync(bed);

        history.ShouldContain(JobId);
        history.ShouldContain(OrchestrationTexts.RunningJobKept);
        history.ShouldNotContain("retryAfterSeconds");
        bed.Llm.Requests[^1].SystemPrompt.ShouldContain(OrchestrationTexts.HistoryCutNote);
    }

    [Test]
    public async Task The_warning_of_an_unknown_outcome_is_still_there()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(
            new Dictionary<string, string?> { ["Orchestration:JobWaitPauseMilliseconds"] = "0" });
        bed.Peer!.OnCall = request => request.Name == FakeAppPeer.CreateDraftTool
            ? FakeAppPeer.Text(DictorJobStatusTests.WorkingText(JobId))
            : new CallToolResult { IsError = true, Content = [new TextContentBlock { Text = """{"code":"failed"}""" }] };

        var history = await ThreeMessagesLaterAsync(bed);

        history.ShouldContain(McpClientOutcomeUnknownTexts.For(OrchestrationTestBed.ConnectionName));
    }

    private static string Marked(string? mark) =>
        mark is null ? Finished : Finished.Replace(DraftEnd, DraftEnd + ",\"insertedValues\":" + mark, StringComparison.Ordinal);

    private static async Task<string> ThreeMessagesLaterAsync(OrchestrationTestBed bed)
    {
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(OrchestrationTestBed.Key(FakeAppPeer.CreateDraftTool), new { text = "x" }));
        var waiting = await bed.RunAsync("Write the letter.");
        var run = await bed.DecideAndSettleAsync(
            waiting.GetProperty("id").GetGuid(), waiting.GetProperty("pending")[0].GetProperty("id").GetGuid(), "Approve");
        foreach (var message in new[] { "Thanks", "What else?", "Make the letter shorter." })
        {
            run = await bed.RunAsync(message, run.GetProperty("id").GetGuid());
        }

        run.GetProperty("status").GetString().ShouldBe(nameof(OrchestrationRunStatus.Answered));
        return string.Join("\n", bed.Llm.Requests[^1].ConversationHistory.Select(message => message.Content));
    }
}
