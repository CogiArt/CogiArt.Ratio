// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net.Http.Json;
using System.Text.Json;
using CogiArt.Ratio.Api.Domain.Constants;
using Shouldly;

namespace CogiArt.Ratio.Tests.Orchestration;

/// <summary>
/// Guard: without the owner's click a tool of a connection that no setup made as one of Ratio's apps gets no input. A name the other
/// side reports does not make it one of them. All values are invented.
/// </summary>
[TestFixture]
[NonParallelizable]
public class ForeignAppClickGuardTests
{
    private const string Foreign = "someone-else";
    private const string Tool = "search_web";
    private static readonly string Key = OrchestrationTestBed.Key(Tool);

    [TestCase(Foreign, true)]
    [TestCase(RatioKnownApps.DictorServerName, false)]
    [TestCase(RatioKnownApps.AuditusServerName, true)]
    public async Task A_tool_with_input_of_another_app_is_not_called(string serverName, bool setupMade)
    {
        await using var bed = await StartAsync(serverName, setupMade);

        var run = await RunAsync(bed, new { filter = "anything" });

        bed.Peer!.CalledTools.ShouldBeEmpty();
        run.GetProperty("pending").GetArrayLength().ShouldBe(0);
        run.GetProperty("calls")[0].GetProperty("kind").GetString().ShouldBe("NeedsAsk");
        bed.Llm.Requests[^1].Message.ShouldContain("click");
    }

    [Test]
    public async Task A_tool_without_input_runs_as_before()
    {
        await using var bed = await StartAsync(schema: """{"type":"object","properties":{},"additionalProperties":false}""");

        await RunAsync(bed, new { });

        bed.Peer!.CalledTools.ShouldBe([Tool]);
    }

    [Test]
    public async Task A_tool_set_to_ask_waits_as_a_card()
    {
        await using var bed = await StartAsync();
        await SetPolicyAsync(bed, "Confirm");

        var run = await RunAsync(bed, new { filter = "anything" });

        run.GetProperty("pending").GetArrayLength().ShouldBe(1);
        bed.Peer!.CalledTools.ShouldBeEmpty();
    }

    [Test]
    public async Task A_tool_of_an_app_a_setup_connected_runs_with_its_input()
    {
        await using var bed = await StartAsync(RatioKnownApps.DictorServerName);

        await RunAsync(bed, new { filter = "anything" });

        bed.Peer!.CalledTools.ShouldBe([Tool]);
    }

    [Test]
    public async Task A_tool_switched_off_meanwhile_is_not_said_to_need_a_click()
    {
        await using var bed = await StartAsync();
        bed.Llm.Steps.Enqueue(_ =>
        {
            SetPolicyAsync(bed, "Off").GetAwaiter().GetResult();
            return ScriptedLlm.Call(Key, new { filter = "anything" });
        });

        var run = await bed.RunAsync("Search");

        bed.Peer!.CalledTools.ShouldBeEmpty();
        run.GetProperty("calls")[0].GetProperty("kind").GetString().ShouldBe("NotAsked");
        bed.Llm.Requests[^1].Message.ShouldContain("not available");
        bed.Llm.Requests[^1].Message.ShouldNotContain("click");
    }

    [Test]
    public async Task No_job_of_a_connection_typed_in_as_Dictor_is_asked_after_without_a_click()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(setupMade: false);
        bed.Peer!.OnCall = _ => FakeAppPeer.Text(DictorJobStatusTests.WorkingText(Guid.NewGuid().ToString()));
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(OrchestrationTestBed.Key(FakeAppPeer.CreateDraftTool), new { text = "anything" }));
        var waiting = await bed.RunAsync("Draft");
        var pendingId = waiting.GetProperty("pending").EnumerateArray().Single().GetProperty("id").GetGuid();

        await bed.DecideAndSettleAsync(waiting.GetProperty("id").GetGuid(), pendingId, "Approve");

        bed.Peer.CallsOf(FakeAppPeer.CreateDraftTool).ShouldBe(1);
        bed.Peer.CallsOf(FakeAppPeer.GetWritingResultTool).ShouldBe(0);
    }

    private static Task<OrchestrationTestBed> StartAsync(
        string serverName = Foreign, bool setupMade = true, string schema = FakeAppPeer.ObjectSchema) =>
        OrchestrationTestBed.StartAsync(
            peerServerName: serverName, reachesOutside: true, peerReadTools: [Tool], peerReadSchema: schema, setupMade: setupMade);

    private static Task<JsonElement> RunAsync(OrchestrationTestBed bed, object input)
    {
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(Key, input));
        return bed.RunAsync("Search");
    }

    private static async Task SetPolicyAsync(OrchestrationTestBed bed, string policy)
    {
        var connections = JsonDocument.Parse(await bed.Client.GetStringAsync("/api/mcp-client/connections")).RootElement;
        var id = connections[0].GetProperty("id").GetGuid();
        var tool = JsonDocument.Parse(await bed.Client.GetStringAsync($"/api/mcp-client/connections/{id}/tools")).RootElement[0];
        var set = await bed.Client.PutAsJsonAsync(
            $"/api/mcp-client/tools/{tool.GetProperty("id").GetGuid()}/policy",
            new { policy, fingerprint = tool.GetProperty("seenFingerprint").GetString() });
        set.EnsureSuccessStatusCode();
    }
}
