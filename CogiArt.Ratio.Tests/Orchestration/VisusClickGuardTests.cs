// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Shouldly;

namespace CogiArt.Ratio.Tests.Orchestration;

/// <summary>
/// Guard: without the owner's click Ratio calls only Visus tools that take no input, and only without arguments. Every other call of a
/// Visus tool waits for the click (tool set to ask, or the library asks after foreign text) or is not made at all. All values are invented.
/// </summary>
[TestFixture]
[NonParallelizable]
public class VisusClickGuardTests
{
    private const string Visus = "cogiart-visus";
    private const string Tool = "search_places";
    private const string ConnectionsPath = "/api/mcp-client/connections";
    private const string Allowed = "Allowed";
    private const string Confirm = "Confirm";
    private static readonly string Key = OrchestrationTestBed.Key(Tool);

    [TestCase(true)]
    [TestCase(false)]
    public async Task A_tool_with_input_that_is_set_to_run_without_asking_is_not_called(bool reachesOutside)
    {
        await using var bed = await StartAsync(FakeAppPeer.ObjectSchema, reachesOutside);
        Ask(bed, new { filter = "Erfundenwil" });

        var run = await bed.RunAsync("Search for it");

        Pending(run).ShouldBe(0);
        bed.Peer!.CalledTools.ShouldBeEmpty();
        bed.Llm.Requests[^1].Message.ShouldContain("Refused");
        run.GetProperty("calls")[0].GetProperty("kind").GetString().ShouldBe("NeedsAsk");
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task A_tool_with_input_is_not_called_without_a_click_also_without_any_argument(bool reachesOutside)
    {
        await using var bed = await StartAsync(FakeAppPeer.ObjectSchema, reachesOutside);
        Ask(bed, null);

        await bed.RunAsync("Search");

        bed.Peer!.CalledTools.ShouldBeEmpty();
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task A_tool_without_input_that_gets_an_argument_is_not_called_without_a_click(bool reachesOutside)
    {
        await using var bed = await StartAsync(FakeAppPeer.NoInputSchema, reachesOutside);
        Ask(bed, new { filter = "Erfundenwil" });

        await bed.RunAsync("Search");

        bed.Peer!.CalledTools.ShouldBeEmpty();
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task A_tool_without_input_runs_at_once(bool reachesOutside)
    {
        await using var bed = await StartAsync(FakeAppPeer.NoInputSchema, reachesOutside);
        Ask(bed, null);

        var run = await bed.RunAsync("Search");

        Pending(run).ShouldBe(0);
        bed.Peer!.CalledTools.ShouldBe([Tool]);
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task A_tool_with_input_that_is_set_to_ask_waits_and_runs_only_after_the_click(bool reachesOutside)
    {
        await using var bed = await StartAsync(FakeAppPeer.ObjectSchema, reachesOutside);
        await SetPolicyAsync(bed, Confirm);
        Ask(bed, new { filter = "Erfundenwil" });

        var run = await bed.RunAsync("Search for it");

        Pending(run).ShouldBe(1);
        bed.Peer!.CalledTools.ShouldBeEmpty();
        await bed.DecideAndSettleAsync(run.GetProperty("id").GetGuid(), run.GetProperty("pending")[0].GetProperty("id").GetGuid(), "Approve");
        bed.Peer.CalledTools.ShouldBe([Tool]);
    }

    [Test]
    public async Task Switching_the_tool_to_run_without_asking_while_the_model_works_does_not_skip_the_click()
    {
        await using var bed = await StartAsync(FakeAppPeer.ObjectSchema, reachesOutside: true);
        await SetPolicyAsync(bed, Confirm);
        bed.Llm.Steps.Enqueue(_ =>
        {
            SetPolicyAsync(bed, Allowed).GetAwaiter().GetResult();
            return ScriptedLlm.Call(Key, new { filter = "Erfundenwil" });
        });

        await bed.RunAsync("Search for it");

        bed.Peer!.CalledTools.ShouldBeEmpty();
    }

    [Test]
    public async Task The_warnings_with_an_argument_are_not_read_without_a_click_and_the_refusal_keeps_its_words()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(
            peerServerName: Visus, reachesOutside: true, peerReadTools: ["get_warnings"], peerReadSchema: FakeAppPeer.NoInputSchema);
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(OrchestrationTestBed.Key("get_warnings"), new { filter = "Erfundenwil" }));

        await bed.RunAsync("Warnings?");

        bed.Peer!.CalledTools.ShouldBeEmpty();
        bed.Llm.Requests[^1].Message.ShouldContain("Refused");
    }

    private static Task<OrchestrationTestBed> StartAsync(string schema, bool reachesOutside) =>
        OrchestrationTestBed.StartAsync(
            peerServerName: Visus, reachesOutside: reachesOutside, peerReadTools: [Tool], peerReadSchema: schema);

    private static void Ask(OrchestrationTestBed bed, object? arguments)
    {
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(Key, arguments));
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text("Done."));
    }

    private static async Task SetPolicyAsync(OrchestrationTestBed bed, string policy)
    {
        var connections = JsonDocument.Parse(await bed.Client.GetStringAsync(ConnectionsPath)).RootElement;
        var id = connections[0].GetProperty("id").GetGuid();
        var tool = JsonDocument.Parse(await bed.Client.GetStringAsync($"{ConnectionsPath}/{id}/tools")).RootElement[0];
        var set = await bed.Client.PutAsJsonAsync(
            $"/api/mcp-client/tools/{tool.GetProperty("id").GetGuid()}/policy",
            new { policy, fingerprint = tool.GetProperty("seenFingerprint").GetString() });
        set.StatusCode.ShouldBe(HttpStatusCode.NoContent, await set.Content.ReadAsStringAsync());
    }

    private static int Pending(JsonElement run) => run.GetProperty("pending").GetArrayLength();
}
