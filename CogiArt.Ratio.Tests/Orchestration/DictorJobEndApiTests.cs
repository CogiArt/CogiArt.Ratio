// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.McpClient.Run;
using CogiArt.Common.Api.McpClient.Store;
using CogiArt.Common.Api.McpClient.Tools;
using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using ModelContextProtocol.Protocol;
using Shouldly;

namespace CogiArt.Ratio.Tests.Orchestration;

/// <summary>
/// How a Dictor job ends, in the forms Dictor sends: the owner is told what is known and nothing more. Done shows nothing extra, a
/// refusal that stored nothing names its reason, a cut answer sends the owner to Dictor, and everything else is unknown with the job's
/// number, never finished. A question that gets no answer is asked again.
/// </summary>
[TestFixture]
[NonParallelizable]
public class DictorJobEndApiTests
{
    private const string Mark = "JOB-MARK-4711";
    private static readonly Guid JobId = Guid.Parse("0b9a8c7d-6e5f-4a3b-9c2d-1e0f2a3b4c5d");
    private static readonly string ResultKey = OrchestrationTestBed.Key(FakeAppPeer.GetWritingResultTool);

    [TestCase("modelFailed", CallNoticeKind.JobModelFailed)]
    [TestCase("noModel", CallNoticeKind.JobNoModel)]
    [TestCase("roundConflict", CallNoticeKind.JobRoundConflict)]
    [TestCase("notFound", CallNoticeKind.JobNotFound)]
    [TestCase("orderReleased", CallNoticeKind.JobOrderReleased)]
    [TestCase("foreignOrder", CallNoticeKind.JobForeignOrder)]
    [TestCase("insertedValues", CallNoticeKind.JobInsertedValues)]
    [TestCase("emptyText", CallNoticeKind.JobEmptyText)]
    public async Task A_refusal_that_stored_nothing_is_named(string code, CallNoticeKind expected)
    {
        await using var bed = await OrchestrationTestBed.StartAsync();

        var run = await RunJobAsync(bed, Refusal(code));

        var notice = Notices(run).ShouldHaveSingleItem();
        notice.GetProperty("kind").GetString().ShouldBe(expected.ToString());
        notice.GetProperty("jobId").ValueKind.ShouldBe(JsonValueKind.Null);
        bed.Llm.Requests[1].Message.ShouldContain(code);
    }

    [TestCase("failed")]
    [TestCase("unknownJob")]
    [TestCase("tokenRevoked")]
    [TestCase("invalidInput")]
    [TestCase("aCodeFromANewerDictor")]
    public async Task Any_other_refusal_is_unknown_with_the_jobs_number(string code)
    {
        await using var bed = await OrchestrationTestBed.StartAsync();

        ShouldBeUnknown(bed, await RunJobAsync(bed, Refusal(code)));
    }

    [TestCase("All fine")]
    [TestCase("{\"status\":\"finished\"}")]
    [TestCase("{\"status\":\"done\",\"status\":\"done\"}")]
    public async Task An_answer_that_cannot_be_read_is_unknown(string text)
    {
        await using var bed = await OrchestrationTestBed.StartAsync();

        ShouldBeUnknown(bed, await RunJobAsync(bed, FakeAppPeer.Text(text)));
    }

    [Test]
    public async Task A_question_of_Dictor_is_a_done_job_that_reaches_the_model()
    {
        await using var bed = await OrchestrationTestBed.StartAsync();

        var run = await RunJobAsync(bed, FakeAppPeer.Text(
            "{\"status\":\"done\",\"turn\":{\"orderId\":\"7\",\"state\":\"AwaitingAnswer\",\"round\":1,\"question\":\"" + Mark + "\"}}"));

        Notices(run).ShouldBeEmpty();
        bed.Llm.Requests[1].Message.ShouldContain(Mark);
    }

    [TestCase(30_000, false)]
    [TestCase(58_000, false)]
    [TestCase(70_000, true)]
    public async Task A_done_answer_is_taken_whole_up_to_the_limit_and_beyond_it_is_read_in_Dictor(int length, bool cut)
    {
        await using var bed = await OrchestrationTestBed.StartAsync();
        var body = new string('a', length) + Mark;

        var run = await RunJobAsync(bed, FakeAppPeer.Text("{\"status\":\"done\",\"turn\":{\"state\":\"Open\",\"question\":\"" + body + "\"}}"));

        if (cut)
        {
            Notices(run).ShouldHaveSingleItem().GetProperty("kind").GetString().ShouldBe(nameof(CallNoticeKind.DoneReadInApp));
            bed.Llm.Requests[1].Message.ShouldNotContain("aaaaaaaaaa");
            bed.Llm.Requests[1].Message.ShouldContain(OrchestrationTexts.DoneTooLong);
        }
        else
        {
            Notices(run).ShouldBeEmpty();
            bed.Llm.Requests[1].Message.ShouldContain(Mark);
        }
    }

    [Test]
    public async Task An_answer_Dictors_server_cut_is_done_too()
    {
        await using var bed = await OrchestrationTestBed.StartAsync();

        var run = await RunJobAsync(bed, FakeAppPeer.Text("{\"status\":\"done\",\"turn\":{\"question\":\"" + Mark + "\n[truncated]"));

        Notices(run).ShouldHaveSingleItem().GetProperty("kind").GetString().ShouldBe(nameof(CallNoticeKind.DoneReadInApp));
        bed.Llm.Requests[1].Message.ShouldNotContain(Mark);
    }

    [Test]
    public async Task A_question_that_times_out_is_asked_again()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(callDeadlineSeconds: 1);
        var questions = 0;

        var run = await RunJobAsync(bed, () =>
        {
            if (++questions == 1)
            {
                Thread.Sleep(TimeSpan.FromSeconds(3));
            }

            return FakeAppPeer.Text("{\"status\":\"done\",\"turn\":{\"question\":\"" + Mark + "\"}}");
        });

        Notices(run).ShouldBeEmpty();
        bed.Llm.Requests[1].Message.ShouldContain(Mark);
        bed.Peer!.CallsOf(FakeAppPeer.GetWritingResultTool).ShouldBeGreaterThan(2);
    }

    [Test]
    public async Task A_job_id_the_library_does_not_take_leaves_nothing_to_ask_and_is_unknown()
    {
        await using var bed = await OrchestrationTestBed.StartAsync();
        bed.Peer!.OnCall = _ => FakeAppPeer.Text(DictorJobStatusTests.WorkingText(JobId.ToString("N")));
        AskOnceThenAnswer(bed);

        var run = await bed.RunAsync("Is it ready?");

        ShouldBeUnknown(bed, run);
        bed.Peer.CallsOf(FakeAppPeer.GetWritingResultTool).ShouldBe(1);
    }

    [Test]
    public async Task A_job_Ratio_may_no_longer_ask_about_still_runs()
    {
        await using var bed = await OrchestrationTestBed.StartAsync();
        bed.Peer!.OnCall = _ =>
        {
            using var context = TestDatabase.CreateContext();
            context.Set<McpClientTool>().Where(tool => tool.Name == FakeAppPeer.GetWritingResultTool)
                .ExecuteUpdate(set => set.SetProperty(tool => tool.Policy, McpClientToolPolicy.Confirm));
            return FakeAppPeer.Text(DictorJobStatusTests.WorkingText(JobId.ToString()));
        };
        AskOnceThenAnswer(bed);

        var run = await bed.RunAsync("Is it ready?");

        Notices(run).ShouldBeEmpty();
        run.GetProperty("calls").EnumerateArray().Select(line => line.GetProperty("kind").GetString())
            .ShouldContain(nameof(CallLineKind.StillWorking));
    }

    [Test]
    public async Task A_card_of_a_reading_tool_says_so()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(reachesOutside: true);
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(OrchestrationTestBed.Key(FakeAppPeer.ListTool), new { filter = "a" }));

        var run = await bed.RunSegmentsAsync([OrchestrationTestBed.Pasted("A mail")]);

        run.GetProperty("pending").EnumerateArray().ShouldHaveSingleItem().GetProperty("reads").GetBoolean().ShouldBeTrue();
    }

    private static CallToolResult Refusal(string code) =>
        new() { IsError = true, Content = [new TextContentBlock { Text = "{\"code\":\"" + code + "\"}" }] };

    private static Task<JsonElement> RunJobAsync(OrchestrationTestBed bed, CallToolResult answer) => RunJobAsync(bed, () => answer);

    /// <summary>The model asks for a job's result, the first answer says it works, Ratio's own question gets the given answer.</summary>
    private static Task<JsonElement> RunJobAsync(OrchestrationTestBed bed, Func<CallToolResult> answer)
    {
        var calls = 0;
        bed.Peer!.OnCall = _ => Interlocked.Increment(ref calls) == 1
            ? FakeAppPeer.Text(DictorJobStatusTests.WorkingText(JobId.ToString()))
            : answer();
        AskOnceThenAnswer(bed);

        return bed.RunAsync("Is it ready?");
    }

    private static void AskOnceThenAnswer(OrchestrationTestBed bed)
    {
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(ResultKey, new { jobId = JobId.ToString() }));
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text("See Dictor."));
    }

    private static List<JsonElement> Notices(JsonElement run) => run.GetProperty("callNotices").EnumerateArray().ToList();

    private static void ShouldBeUnknown(OrchestrationTestBed bed, JsonElement run)
    {
        var notice = Notices(run).ShouldHaveSingleItem();
        notice.GetProperty("kind").GetString().ShouldBe(nameof(CallNoticeKind.OutcomeUnknown));
        bed.Llm.Requests[1].Message.ShouldContain(nameof(McpClientCallOutcome.OutcomeUnknown));
    }
}
