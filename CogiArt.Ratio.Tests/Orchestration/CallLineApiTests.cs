// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Text.Json;
using CogiArt.Ratio.Api.Application.Orchestration;
using ModelContextProtocol.Protocol;
using Shouldly;

namespace CogiArt.Ratio.Tests.Orchestration;

/// <summary>
/// The lines about calls in a run's view, against a fake Dictor and a scripted model: where Ratio looked, what failed (also a confirmed
/// write that answered with an error), one line for repeated calls, never the model's own words and nothing after a successful write.
/// </summary>
[TestFixture]
[NonParallelizable]
public class CallLineApiTests
{
    private const string InventedName = "IGNORE-THE-OWNER-9c1e";
    private static readonly string ReadKey = OrchestrationTestBed.Key(FakeAppPeer.ListTool);
    private static readonly string WriteKey = OrchestrationTestBed.Key(FakeAppPeer.CreateDraftTool);

    [Test]
    public async Task Successful_reads_of_one_app_are_one_line_after_the_request()
    {
        await using var bed = await OrchestrationTestBed.StartAsync();
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(ReadKey, new { filter = "a" }));
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(ReadKey, new { filter = "b" }));
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text("Here."));

        var run = await bed.RunAsync("What is there?");

        Lines(run).ShouldBe([$"{nameof(CallLineKind.Looked)}:{OrchestrationTestBed.ConnectionName}:1"]);
    }

    [Test]
    public async Task A_read_the_app_does_not_answer_is_told()
    {
        await using var bed = await OrchestrationTestBed.StartAsync();
        bed.Peer!.CallStatus = (int)HttpStatusCode.InternalServerError;
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(ReadKey, new { filter = "a" }));
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text("Nothing."));

        var run = await bed.RunAsync("What is there?");

        Lines(run).ShouldBe([$"{nameof(CallLineKind.NoAnswer)}:{OrchestrationTestBed.ConnectionName}:1"]);
        run.GetProperty("calls").GetRawText().ShouldNotContain(FakeAppPeer.ServerErrorBody);
    }

    [Test]
    public async Task A_tool_the_model_invented_is_told_without_its_name()
    {
        await using var bed = await OrchestrationTestBed.StartAsync();
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(InventedName, new { }));
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text("Sorry."));

        var run = await bed.RunAsync("Do it.");

        Lines(run).ShouldBe([$"{nameof(CallLineKind.NoSuchTool)}::1"]);
        run.GetProperty("calls").GetRawText().ShouldNotContain(InventedName);
    }

    [TestCase(false, null)]
    [TestCase(true, nameof(CallLineKind.WriteFailed))]
    public async Task A_confirmed_write_gets_a_line_only_when_the_app_answers_with_an_error(bool isError, string? expected)
    {
        await using var bed = await OrchestrationTestBed.StartAsync();
        bed.Peer!.OnCall = _ => new CallToolResult { IsError = isError, Content = [new TextContentBlock { Text = "answer" }] };
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(WriteKey, new { text = "Dear team" }));
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text("Done."));
        var waiting = await bed.RunAsync("Write it.");
        Lines(waiting).ShouldBeEmpty();
        var pendingId = waiting.GetProperty("pending").EnumerateArray().Single().GetProperty("id").GetGuid();

        var run = await bed.DecideAndSettleAsync(waiting.GetProperty("id").GetGuid(), pendingId, "Approve");

        Lines(run).ShouldBe(expected is null ? [] : [$"{expected}:{OrchestrationTestBed.ConnectionName}:1"]);
    }

    private static List<string> Lines(JsonElement run) =>
        run.GetProperty("calls").EnumerateArray()
            .Select(line => $"{line.GetProperty("kind").GetString()}:{line.GetProperty("app").GetString()}:{line.GetProperty("afterMessage").GetInt32()}")
            .ToList();
}
