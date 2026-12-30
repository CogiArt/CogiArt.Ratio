// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Text.Json;
using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.McpClient.Store;
using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Presentation.Hosting;
using CogiArt.Ratio.Tests.Integration;
using CogiArt.Ratio.Tests.Orchestration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Net.Http.Headers;
using Shouldly;

namespace CogiArt.Ratio.Tests.Api;

/// <summary>
/// What a page that shows several apps may do with a connection: check it, read its tools again and switch it or one tool off, never
/// anything that switches on; a switched off connection is left to Ratio's own page. All values are invented.
/// </summary>
[TestFixture]
[NonParallelizable]
public class ConnectionSwitchApiTests
{
    private const string FrameOrigin = "https://frame.example";
    private const string Connections = "/api/mcp-client/connections";

    [Test]
    public async Task A_connection_is_switched_off_and_keeps_its_name_and_its_outward_switch()
    {
        await using var bed = await StartAsync();
        var before = await ConnectionAsync(bed);
        var path = $"/api/connections/{Id(before)}/switch-off";

        (await PostAsync(bed, path)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await PostAsync(bed, path)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var after = await ConnectionAsync(bed);
        after.GetProperty("enabled").GetBoolean().ShouldBeFalse();
        after.GetProperty("name").GetString().ShouldBe(before.GetProperty("name").GetString());
        after.GetProperty("reachesOutside").GetBoolean().ShouldBe(before.GetProperty("reachesOutside").GetBoolean());
    }

    [Test]
    public async Task A_tool_is_switched_off_and_stays_off_when_the_tools_are_read_again()
    {
        await using var bed = await StartAsync();
        var connectionId = Id(await ConnectionAsync(bed));
        var tool = (await ToolsAsync(bed, connectionId)).First(one => Policy(one) != nameof(McpClientToolPolicy.Off));

        (await PostAsync(bed, $"/api/connections/tools/{Id(tool)}/switch-off")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await PostAsync(bed, $"{Connections}/{connectionId}/tools/refresh")).StatusCode.ShouldBe(HttpStatusCode.OK);

        Policy((await ToolsAsync(bed, connectionId)).Single(one => Id(one) == Id(tool))).ShouldBe(nameof(McpClientToolPolicy.Off));
    }

    [Test]
    public async Task A_tool_found_by_a_refresh_from_the_shared_page_arrives_off()
    {
        await using var bed = await StartAsync();
        var connectionId = Id(await ConnectionAsync(bed));
        await using (var context = TestDatabase.CreateContext())
        {
            await context.Set<McpClientTool>().ExecuteDeleteAsync();
        }

        (await PostAsync(bed, $"{Connections}/{connectionId}/tools/refresh")).StatusCode.ShouldBe(HttpStatusCode.OK);

        var tools = await ToolsAsync(bed, connectionId);
        tools.ShouldNotBeEmpty();
        tools.ShouldAllBe(one => Policy(one) == nameof(McpClientToolPolicy.Off));
    }

    [TestCase("test")]
    [TestCase("tools/refresh")]
    public async Task A_switched_off_connection_is_checked_from_ratios_own_page_only(string step)
    {
        await using var bed = await StartAsync();
        var connectionId = Id(await ConnectionAsync(bed));
        var path = $"{Connections}/{connectionId}/{step}";
        (await PostAsync(bed, path)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await PostAsync(bed, $"/api/connections/{connectionId}/switch-off")).EnsureSuccessStatusCode();
        var calls = bed.Peer.Methods.Count;

        var refused = await PostAsync(bed, path);

        refused.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        refused.Headers.GetValues(KcFreshSignIn.HeaderName).ShouldBe([KcFreshSignIn.OwnPageValue]);
        bed.Peer.Methods.Count.ShouldBe(calls);
        FromOwnPage(bed);
        (await PostAsync(bed, path)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task A_call_that_waits_for_the_owner_does_not_run_after_its_connection_or_tool_is_switched_off(bool wholeConnection)
    {
        await using var bed = await StartAsync();
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(OrchestrationTestBed.Key(FakeAppPeer.CreateDraftTool), new { text = "Dear team" }));
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text("Done."));
        var run = await bed.RunAsync("Draft a letter");
        run.GetProperty("status").GetString().ShouldBe(nameof(OrchestrationRunStatus.AwaitingConfirmation));
        var pendingId = Id(run.GetProperty("pending").EnumerateArray().Single());
        var connectionId = Id(await ConnectionAsync(bed));
        var tool = (await ToolsAsync(bed, connectionId)).Single(one => one.GetProperty("name").GetString() == FakeAppPeer.CreateDraftTool);
        var path = wholeConnection ? $"/api/connections/{connectionId}/switch-off" : $"/api/connections/tools/{Id(tool)}/switch-off";

        (await PostAsync(bed, path)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        // The owner says yes on Ratio's own page, the only place that takes it for a writing call.
        FromOwnPage(bed);
        var after = await bed.DecideAndSettleAsync(Id(run), pendingId, "Approve");

        after.GetProperty("pending").GetArrayLength().ShouldBe(0);
        bed.Peer!.CalledTools.ShouldBeEmpty();
    }

    [TestCase("/api/connections/{0}/switch-off")]
    [TestCase("/api/connections/tools/{0}/switch-off")]
    public async Task Something_unknown_is_not_found(string path)
    {
        await using var bed = await StartAsync();

        (await PostAsync(bed, string.Format(System.Globalization.CultureInfo.InvariantCulture, path, Guid.NewGuid())))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    private static async Task<OrchestrationTestBed> StartAsync()
    {
        var bed = await OrchestrationTestBed.StartAsync(
            new Dictionary<string, string?> { [RatioHostingSettings.FrameOriginsKey + ":0"] = FrameOrigin });
        From(bed, FrameOrigin);
        return bed;
    }

    private static void FromOwnPage(OrchestrationTestBed bed) => From(bed, bed.Client.BaseAddress!.GetLeftPart(UriPartial.Authority));

    private static void From(OrchestrationTestBed bed, string origin)
    {
        bed.Client.DefaultRequestHeaders.Remove(HeaderNames.Origin);
        bed.Client.DefaultRequestHeaders.Add(HeaderNames.Origin, origin);
    }

    private static Task<HttpResponseMessage> PostAsync(OrchestrationTestBed bed, string path) => bed.Client.PostAsync(path, null);

    private static async Task<JsonElement> ConnectionAsync(OrchestrationTestBed bed) =>
        JsonDocument.Parse(await bed.Client.GetStringAsync(Connections)).RootElement[0];

    private static async Task<List<JsonElement>> ToolsAsync(OrchestrationTestBed bed, Guid connectionId) =>
        [.. JsonDocument.Parse(await bed.Client.GetStringAsync($"{Connections}/{connectionId}/tools")).RootElement.EnumerateArray()];

    private static Guid Id(JsonElement element) => element.GetProperty("id").GetGuid();

    private static string? Policy(JsonElement tool) => tool.GetProperty("policy").GetString();
}
