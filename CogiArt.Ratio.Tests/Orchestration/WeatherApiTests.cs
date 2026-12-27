// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using CogiArt.Common.Api.McpClient.Run;
using ModelContextProtocol.Protocol;
using Shouldly;

namespace CogiArt.Ratio.Tests.Orchestration;

/// <summary>
/// The weather out of Visus, with a scripted model and a fake Visus on a connection that can pass things on: no click, also after foreign
/// text and a second time; the source comes from the program; what Visus answers is foreign text; and the instructions about the weather
/// are there only while the tool is. All values are invented.
/// </summary>
[TestFixture]
[NonParallelizable]
public class WeatherApiTests
{
    private const string Visus = "cogiart-visus";
    private const string Tool = "get_weather";
    private const string Ready =
        """{"untrustedExternalContent":true,"data":{"status":"ready","place":"Erfundenwil","source":"MeteoSchweiz","days":[]}}""";
    private const string NoPlace = """{"untrustedExternalContent":true,"data":{"status":"noPlace"}}""";
    private const string InstructionMark = "call get_weather";
    private static readonly string Key = OrchestrationTestBed.Key(Tool);

    [Test]
    public async Task The_weather_needs_no_click_the_first_time_the_second_time_or_after_pasted_text()
    {
        await using var bed = await StartAsync(Ready);
        Ask(bed);
        var first = await bed.RunAsync("What will the weather be tomorrow?");
        Ask(bed);
        var second = await bed.RunSegmentsAsync(
            [OrchestrationTestBed.Speech("And again?"), OrchestrationTestBed.Pasted("A mail")], first.GetProperty("id").GetGuid());

        Pending(first).ShouldBe(0);
        Pending(second).ShouldBe(0);
        bed.Peer!.CallsOf(Tool).ShouldBe(2);
    }

    [Test]
    public async Task The_program_names_the_source_even_when_the_model_does_not()
    {
        await using var bed = await StartAsync(Ready);
        Ask(bed);

        var run = await bed.RunAsync("What will the weather be tomorrow?");

        Lines(run).ShouldBe(["WeatherLooked"]);
        run.GetProperty("calls").GetRawText().ShouldNotContain("Erfundenwil");
    }

    [Test]
    public async Task Without_a_chosen_place_no_source_is_named_and_nothing_else_is_called()
    {
        await using var bed = await StartAsync(NoPlace);
        Ask(bed);

        var run = await bed.RunAsync("What will the weather be tomorrow?");

        Lines(run).ShouldBe(["Looked"]);
        bed.Peer!.CalledTools.ShouldBe([Tool]);
        bed.Llm.Requests[^1].Message.ShouldContain("noPlace");
        bed.Llm.Requests[^1].SystemPrompt.ShouldContain("«Wetter bei dir»");
    }

    [TestCase("{\"untrustedExternalContent\":true,\"data\":{\"status\":1}}")]
    [TestCase("{\"untrustedExternalContent\":true,\"data\":{\"status\":\"ready\",\"status\":\"ready\"}}")]
    [TestCase("ready")]
    [TestCase("[]")]
    public async Task An_answer_that_does_not_plainly_say_ready_names_no_source(string answer)
    {
        await using var bed = await StartAsync(answer);
        Ask(bed);

        Lines(await bed.RunAsync("What will the weather be tomorrow?")).ShouldBe(["Looked"]);
    }

    [Test]
    public async Task What_visus_answers_counts_as_foreign_text()
    {
        await using var bed = await StartAsync(Ready);
        Ask(bed);

        var run = await bed.RunAsync("What will the weather be tomorrow?");
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(OrchestrationTestBed.Key("search_web"), new { filter = "Erfundenwil" }));
        var next = await bed.RunAsync("Search for it", run.GetProperty("id").GetGuid());

        bed.Llm.Requests[1].Message.ShouldContain("untrustedExternalContent");
        next.GetProperty("pending")[0].GetProperty("reason").GetString().ShouldBe(nameof(McpClientConfirmReason.ForeignContentOutward));
        bed.Peer!.CallsOf("search_web").ShouldBe(0);
    }

    [Test]
    public async Task A_weather_tool_that_takes_input_waits_after_foreign_text()
    {
        await using var bed = await StartAsync(Ready, schema: FakeAppPeer.ObjectSchema);
        Ask(bed);

        var run = await bed.RunSegmentsAsync([OrchestrationTestBed.Speech("Weather?"), OrchestrationTestBed.Pasted("A mail")]);

        Pending(run).ShouldBe(1);
        bed.Peer!.CallsOf(Tool).ShouldBe(0);
    }

    [Test]
    public async Task Another_app_with_a_tool_of_that_name_gets_neither_the_source_nor_the_instruction()
    {
        await using var bed = await StartAsync(Ready, serverName: "someone-else");
        Ask(bed);

        var run = await bed.RunAsync("What will the weather be tomorrow?");

        Lines(run).ShouldBe(["Looked"]);
        bed.Llm.Requests[0].SystemPrompt.ShouldNotContain(InstructionMark);
        bed.Llm.Requests[0].SystemPrompt.ShouldContain("- Visus: not connected");
    }

    [Test]
    public async Task With_visus_the_prompt_says_how_to_answer_about_the_weather()
    {
        await using var bed = await StartAsync(Ready);

        await bed.RunAsync("Hello");

        var prompt = bed.Llm.Requests[0].SystemPrompt;
        prompt.ShouldContain(InstructionMark);
        prompt.ShouldContain("whole day");
        prompt.ShouldContain("take none from the conversation");
        prompt.ShouldNotContain("Visus: not connected");
    }

    private static async Task<OrchestrationTestBed> StartAsync(
        string answer, string serverName = Visus, string schema = FakeAppPeer.NoInputSchema)
    {
        var bed = await OrchestrationTestBed.StartAsync(
            peerServerName: serverName, reachesOutside: true, peerReadTools: [Tool, "search_web"], peerReadSchema: schema);
        bed.Peer!.OnCall = _ => new CallToolResult { Content = [new TextContentBlock { Text = answer }] };
        return bed;
    }

    private static void Ask(OrchestrationTestBed bed)
    {
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(Key));
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text("Rain."));
    }

    private static int Pending(JsonElement run) => run.GetProperty("pending").GetArrayLength();

    private static List<string?> Lines(JsonElement run) =>
        [.. run.GetProperty("calls").EnumerateArray().Select(line => line.GetProperty("kind").GetString())];
}
