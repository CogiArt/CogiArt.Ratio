// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net.Http.Json;
using System.Text.Json;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.McpClient.Run;
using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Api.Domain.Memory;
using CogiArt.Ratio.Tests.Integration;
using ModelContextProtocol.Protocol;
using Shouldly;

namespace CogiArt.Ratio.Tests.Orchestration;

/// <summary>
/// With a connection that can pass things on, every way foreign text enters a conversation makes the next call wait for the owner:
/// pasted text, a message of unknown origin, a remembered item of pasted origin, a marked conversation that goes on, and a call's
/// answer. A question about a running job needs no click, and a job never counts as finished unless the answer says so. No call of
/// the code starts a run as not foreign.
/// </summary>
[TestFixture]
[NonParallelizable]
public class ForeignContentOutwardApiTests
{
    private const string DoneText = "{\"status\":\"done\",\"orderId\":\"7\",\"note\":\"DONE-MARK-4711\"}";
    private static readonly Guid JobId = Guid.Parse("0b9a8c7d-6e5f-4a3b-9c2d-1e0f2a3b4c5d");
    private static readonly string ReadKey = OrchestrationTestBed.Key(FakeAppPeer.ListTool);

    [Test]
    public async Task The_owners_own_words_let_the_first_read_run()
    {
        await using var bed = await StartAsync();
        ReadThenAnswer(bed);

        var run = await bed.RunAsync("What is there?");

        Pending(run).ShouldBeEmpty();
        bed.Peer!.CallsOf(FakeAppPeer.ListTool).ShouldBe(1);
    }

    [Test]
    public async Task Pasted_text_makes_the_first_read_wait()
    {
        await using var bed = await StartAsync();
        ReadThenAnswer(bed);

        var run = await bed.RunSegmentsAsync([OrchestrationTestBed.Speech("Look this up"), OrchestrationTestBed.Pasted("A mail")]);

        ShouldWaitForForeignContent(bed, run);
    }

    [Test]
    public async Task A_message_of_unknown_origin_makes_the_first_read_wait()
    {
        await using var bed = await StartAsync();
        ReadThenAnswer(bed);

        var response = await bed.Client.PostAsJsonAsync(OrchestrationTestBed.RunsPath, new { message = "What is there?" });
        var run = await bed.SettledAsync(JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.Clone());

        ShouldWaitForForeignContent(bed, run);
    }

    [Test]
    public async Task A_remembered_item_of_pasted_origin_makes_the_first_read_wait()
    {
        await using var bed = await StartAsync();
        var now = DateTime.UtcNow;
        await using (var context = TestDatabase.CreateContext())
        {
            context.Add(new MemoryItem
            {
                Id = Guid.NewGuid(), OwnerId = SingleOwnerId.OwnerId, Kind = MemoryKind.Rule, Text = "Atlas is for the Spitex.",
                OriginQuote = "Original", Keywords = ["Atlas"], Origin = MemoryItemOrigin.PastedByCommand, Status = MemoryItemStatus.Active,
                CreatedUtc = now, ChangedUtc = now, ReviewUtc = now.AddDays(MemoryLimits.ReviewAfterDays),
            });
            await context.SaveChangesAsync();
        }

        ReadThenAnswer(bed);

        ShouldWaitForForeignContent(bed, await bed.RunAsync("What is there?"));
    }

    [Test]
    public async Task A_marked_conversation_that_goes_on_stays_marked()
    {
        await using var bed = await StartAsync();
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text("Read."));
        var first = await bed.RunSegmentsAsync([OrchestrationTestBed.Pasted("A mail")]);
        ReadThenAnswer(bed);

        var next = await bed.RunAsync("And what is there?", first.GetProperty("id").GetGuid());

        ShouldWaitForForeignContent(bed, next);
    }

    [Test]
    public async Task A_calls_answer_makes_the_second_read_wait()
    {
        await using var bed = await StartAsync();
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(ReadKey, new { filter = "a" }));
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(ReadKey, new { filter = "b" }));

        var run = await bed.RunAsync("What is there?");

        Pending(run).Single().GetProperty("reason").GetString().ShouldBe(nameof(McpClientConfirmReason.ForeignContentOutward));
        bed.Peer!.CallsOf(FakeAppPeer.ListTool).ShouldBe(1);
    }

    [Test]
    public async Task A_question_about_an_approved_job_needs_no_click()
    {
        await using var bed = await StartAsync();
        var run = await ApproveWritingJobAsync(bed, FakeAppPeer.Text(DoneText));

        Pending(run).ShouldBeEmpty();
        bed.Peer!.CallsOf(FakeAppPeer.GetWritingResultTool).ShouldBe(1);
        bed.Llm.Requests[1].Message.ShouldContain("DONE-MARK-4711");
        run.GetProperty("callNotices").GetArrayLength().ShouldBe(0);
    }

    [TestCase(true, "{\"status\":\"failed\"}")]
    [TestCase(false, "{\"status\":\"failed\",\"note\":\"DONE-MARK-4711\"}")]
    [TestCase(false, "All fine, DONE-MARK-4711")]
    public async Task A_job_whose_question_does_not_answer_done_is_unknown_and_never_finished(bool isError, string answer)
    {
        await using var bed = await StartAsync();
        var run = await ApproveWritingJobAsync(
            bed, new CallToolResult { IsError = isError, Content = [new TextContentBlock { Text = answer }] });

        run.GetProperty("callNotices").EnumerateArray().Single().GetProperty("kind").GetString()
            .ShouldBe(nameof(CallNoticeKind.OutcomeUnknown));
        bed.Llm.Requests[1].Message.ShouldContain(nameof(McpClientCallOutcome.OutcomeUnknown));
        bed.Llm.Requests[1].Message.ShouldNotContain("DONE-MARK-4711");
    }

    [Test]
    public void No_call_in_the_code_starts_a_run_as_not_foreign()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "CogiArt.Ratio.slnx")))
        {
            folder = folder.Parent;
        }

        var sources = Directory.EnumerateFiles(Path.Combine(folder.ShouldNotBeNull().FullName, "CogiArt.Ratio.Api"), "*.cs", SearchOption.AllDirectories)
            .Where(file => File.ReadAllText(file).Contains("BeginRun(", StringComparison.Ordinal))
            .ToList();

        sources.ShouldNotBeEmpty();
        sources.ShouldAllBe(file => !System.Text.RegularExpressions.Regex.IsMatch(File.ReadAllText(file), @"BeginRun\(\s*(foreignContent\s*:\s*)?false"));
    }

    private static Task<OrchestrationTestBed> StartAsync() => OrchestrationTestBed.StartAsync(reachesOutside: true);

    private static void ReadThenAnswer(OrchestrationTestBed bed)
    {
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(ReadKey, new { filter = "a" }));
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text("Found."));
    }

    private static async Task<JsonElement> ApproveWritingJobAsync(OrchestrationTestBed bed, CallToolResult answer)
    {
        bed.Peer!.OnCall = request => request.Name == FakeAppPeer.CreateDraftTool
            ? FakeAppPeer.Text(DictorJobStatusTests.WorkingText(JobId.ToString()))
            : answer;
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(OrchestrationTestBed.Key(FakeAppPeer.CreateDraftTool), new { text = "Dear team" }));
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text("See Dictor."));
        var run = await bed.RunAsync("Draft a letter");

        return await bed.DecideAndSettleAsync(run.GetProperty("id").GetGuid(), Pending(run).Single().GetProperty("id").GetGuid(), "Approve");
    }

    private static List<JsonElement> Pending(JsonElement run) => run.GetProperty("pending").EnumerateArray().ToList();

    private static void ShouldWaitForForeignContent(OrchestrationTestBed bed, JsonElement run)
    {
        Pending(run).Single().GetProperty("reason").GetString().ShouldBe(nameof(McpClientConfirmReason.ForeignContentOutward));
        bed.Peer!.CallsOf(FakeAppPeer.ListTool).ShouldBe(0);
    }
}
