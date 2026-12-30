// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CogiArt.Common.Api.McpClient.Run;
using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Infrastructure.Persistence.Conversations;
using CogiArt.Ratio.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace CogiArt.Ratio.Tests.Orchestration;

/// <summary>
/// Heard text over the API: it is stored as pasted with the mark, reaches the model unwrapped and does not mark the conversation as
/// foreign, so reads go on as for typed words while a write still waits for the owner's click; a spoken yes never answers a waiting
/// card; a version without the mark reads the stored run.
/// </summary>
[TestFixture]
[NonParallelizable]
public class HeardSegmentsApiTests
{
    private static readonly string ReadKey = OrchestrationTestBed.Key(FakeAppPeer.ListTool);

    private static object Heard(string text) => new { kind = "Heard", text };

    [Test]
    public async Task Heard_text_is_pasted_with_the_mark_reaches_the_model_unwrapped_and_is_not_foreign()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);

        var run = await bed.RunSegmentsAsync([OrchestrationTestBed.Speech("typed"), Heard("what is on today"), OrchestrationTestBed.Pasted("mail")]);

        var segments = Segments(run);
        segments.Select(segment => segment.GetProperty("kind").GetString()).ShouldBe(["Speech", "Pasted", "Pasted"]);
        segments[1].GetProperty("heard").GetBoolean().ShouldBeTrue();
        segments[0].TryGetProperty("heard", out _).ShouldBeFalse();
        segments[2].TryGetProperty("heard", out _).ShouldBeFalse();
        var message = bed.Llm.Requests[0].Message;
        message.ShouldStartWith("typed\nwhat is on today\n<<pasted-text ");
    }

    [Test]
    public async Task A_heard_message_alone_is_not_foreign()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);

        var run = await bed.RunSegmentsAsync([Heard("what is on today")]);

        run.GetProperty("foreignContent").GetBoolean().ShouldBeFalse();
        bed.Llm.Requests[0].Message.ShouldBe("what is on today");
    }

    [Test]
    public async Task The_kind_is_read_exactly_and_a_client_cannot_mark_speech()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);

        var run = await bed.RunSegmentsAsync([new { kind = "heard", text = "a" }, new { kind = "Speech", text = "b", heard = true }, new { kind = "Pasted", text = "c", heard = true }]);

        Segments(run).Count(segment => segment.EnumerateObject().Any(property => property.Name == "heard")).ShouldBe(0);
        run.GetProperty("foreignContent").GetBoolean().ShouldBeTrue();
    }

    [Test]
    public async Task The_mark_is_still_there_after_a_restart_and_the_history_stays_unwrapped()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        var run = await bed.RunSegmentsAsync([Heard("what is on today")]);
        await bed.IdleAsync();

        await bed.RestartAsync();

        var id = run.GetProperty("id").GetGuid();
        Segments(await bed.ReadAsync(id))[0].GetProperty("heard").GetBoolean().ShouldBeTrue();
        await bed.RunAsync("and tomorrow", id);
        bed.Llm.Requests[^1].ConversationHistory[0].Content.ShouldBe("what is on today");
    }

    [Test]
    public async Task A_version_without_the_mark_reads_the_stored_run_and_sees_pasted_text()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        await bed.RunSegmentsAsync([Heard("what is on today")]);
        await bed.IdleAsync();

        await using var context = TestDatabase.CreateContext();
        var data = (await context.Set<ConversationRunRow>().AsNoTracking().SingleAsync()).Data;
        data.ShouldContain("\"heard\": true");
        var old = JsonSerializer.Deserialize<OldShapeRunRecord>(data, ConversationArchive.Json).ShouldNotBeNull();

        old.OwnerSegments.ShouldHaveSingleItem().Kind.ShouldBe(MessageSegmentKind.Pasted);
        old.Messages[0].Segments.ShouldHaveSingleItem().Kind.ShouldBe(MessageSegmentKind.Pasted);
    }

    [TestCase("{\"kind\":\"Pasted\",\"text\":\"x\"}")]
    [TestCase("{\"kind\":\"Speech\",\"text\":\"x\",\"heard\":true}")]
    public void A_stored_segment_without_the_mark_or_of_speech_is_not_heard(string json)
    {
        JsonSerializer.Deserialize<MessageSegment>(json, ConversationArchive.Json)!.Heard.ShouldBeFalse();
    }

    [Test]
    public void A_copy_that_becomes_speech_loses_the_mark()
    {
        (new MessageSegment(MessageSegmentKind.Pasted, "x") { Heard = true } with { Kind = MessageSegmentKind.Speech }).Heard.ShouldBeFalse();
    }

    [Test]
    public async Task After_a_heard_request_an_allowed_read_runs_like_after_typed_words_and_a_write_waits()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(reachesOutside: true);
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(ReadKey, new { filter = "a" }));
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text("Found."));
        await bed.RunSegmentsAsync([Heard("what is there")]);
        bed.Peer!.CallsOf(FakeAppPeer.ListTool).ShouldBe(1);

        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(OrchestrationTestBed.Key(FakeAppPeer.CreateDraftTool), new { text = "Dear team" }));
        var write = await bed.RunSegmentsAsync([Heard("write to the team and send it")]);

        write.GetProperty("status").GetString().ShouldBe(nameof(OrchestrationRunStatus.AwaitingConfirmation));
        bed.Peer.CallsOf(FakeAppPeer.CreateDraftTool).ShouldBe(0);
    }

    [Test]
    public async Task A_voice_only_conversation_has_its_first_line_in_the_list()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        await bed.RunSegmentsAsync([Heard("what is on today")]);

        var list = JsonDocument.Parse(await bed.Client.GetStringAsync("/api/conversations")).RootElement;

        list.GetProperty("conversations")[0].GetProperty("title").GetString().ShouldBe("what is on today");
    }

    [Test]
    public async Task A_typed_command_after_a_restart_in_a_conversation_with_heard_text_is_a_card()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        var run = await bed.RunSegmentsAsync([Heard("what is on today")]);
        var id = run.GetProperty("id").GetGuid();
        await bed.MemorySettledAsync(id);
        await bed.IdleAsync();
        await bed.RestartAsync();
        bed.PassLlm.Steps.Enqueue(_ => ScriptedLlm.Text(
            "{\"entries\":[{\"kind\":\"Rule\",\"text\":\"Keep answers short.\",\"quote\":\"merk dir: kurz\",\"command\":true}]}"));

        var next = (await bed.RunAsync("merk dir: kurz", id)).GetProperty("id").GetGuid();
        var memory = (await bed.MemorySettledAsync(next)).GetProperty("memory");

        memory.GetProperty("stored").GetArrayLength().ShouldBe(0);
        var card = memory.GetProperty("offered").EnumerateArray().ShouldHaveSingleItem();
        card.GetProperty("heard").GetBoolean().ShouldBeFalse();
    }

    [TestCase("yes")]
    [TestCase("Ja, mach das")]
    public async Task A_spoken_yes_never_answers_a_waiting_card(string spoken)
    {
        await using var bed = await OrchestrationTestBed.StartAsync();
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(OrchestrationTestBed.Key(FakeAppPeer.CreateDraftTool), new { text = "Dear team" }));
        var waiting = await bed.RunAsync("Draft a letter");
        var id = waiting.GetProperty("id").GetGuid();

        foreach (var continued in new Guid?[] { id, null })
        {
            var response = await bed.Client.PostAsJsonAsync(
                OrchestrationTestBed.RunsPath, new { segments = new[] { Heard(spoken) }, continueRunId = continued });
            response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        }

        (await bed.ReadAsync(id)).GetProperty("pending").GetArrayLength().ShouldBe(1);
        bed.Peer!.CallsOf(FakeAppPeer.CreateDraftTool).ShouldBe(0);
    }

    private static List<JsonElement> Segments(JsonElement run) => run.GetProperty("messages")[0].GetProperty("segments").EnumerateArray().ToList();
}
