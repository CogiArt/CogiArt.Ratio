// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net.Http.Json;
using System.Text.Json;
using CogiArt.Common.Api.AboutMe;
using CogiArt.Ratio.Api.Domain.Constants;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Shouldly;

namespace CogiArt.Ratio.Tests.Orchestration;

/// <summary>
/// Guard: a call to an app that is none of Ratio's own does not run without asking when its input holds the owner's town, work place or
/// whole call name as a word; the owner is told to set the tool to ask, and a tool set to ask asks as before. All values are invented.
/// </summary>
[TestFixture]
[NonParallelizable]
public class OwnerDetailOutwardGuardTests
{
    private const string Foreign = "someone-else";
    private const string Tool = "search_web";
    private static readonly string Key = OrchestrationTestBed.Key(Tool);

    [TestCase(AboutMeKind.HomeTown)]
    [TestCase(AboutMeKind.WorkPlace)]
    [TestCase(AboutMeKind.CallName)]
    public async Task A_detail_in_the_input_is_refused_and_the_owner_is_told_what_to_do(AboutMeKind kind)
    {
        await using var bed = await StartAsync();

        var run = await RunAsync(bed, "weather in " + EveryDetailReader.Marker(kind).ToUpperInvariant() + ", please");

        bed.Peer!.CalledTools.ShouldBeEmpty();
        run.GetProperty("pending").GetArrayLength().ShouldBe(0);
        run.GetProperty("calls")[0].GetProperty("kind").GetString().ShouldBe("NeedsAsk");
    }

    [Test]
    public async Task A_detail_deeper_in_the_input_is_found_too()
    {
        await using var bed = await StartAsync();
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(Key, new { query = new { places = new[] { EveryDetailReader.Marker(AboutMeKind.HomeTown) } } }));

        await bed.RunAsync("Search");

        bed.Peer!.CalledTools.ShouldBeEmpty();
    }

    [TestCase("nothing about the owner")]
    [TestCase("xmarker-homeTown-7q")]
    [TestCase("marker-homeTown-7qx")]
    public async Task Without_a_detail_as_a_whole_word_the_tool_runs_as_before(string filter)
    {
        await using var bed = await StartAsync();

        await RunAsync(bed, filter);

        bed.Peer!.CalledTools.ShouldBe([Tool]);
    }

    [Test]
    public async Task A_tool_set_to_ask_asks_as_before()
    {
        await using var bed = await StartAsync();
        await SetToAskAsync(bed);

        var run = await RunAsync(bed, EveryDetailReader.Marker(AboutMeKind.HomeTown));

        run.GetProperty("pending").GetArrayLength().ShouldBe(1);
        bed.Peer!.CalledTools.ShouldBeEmpty();
    }

    [TestCase(RatioKnownApps.AuditusServerName)]
    [TestCase(RatioKnownApps.DictorServerName)]
    public async Task The_owners_own_apps_are_not_held_back(string serverName)
    {
        await using var bed = await StartAsync(serverName);

        await RunAsync(bed, EveryDetailReader.Marker(AboutMeKind.HomeTown));

        bed.Peer!.CalledTools.ShouldBe([Tool]);
    }

    private static Task<OrchestrationTestBed> StartAsync(string serverName = Foreign) =>
        OrchestrationTestBed.StartAsync(
            peerServerName: serverName, reachesOutside: true, peerReadTools: [Tool], services: collection =>
            {
                collection.RemoveAll<IAboutMeReader>();
                collection.AddScoped<IAboutMeReader, EveryDetailReader>();
            });

    private static Task<JsonElement> RunAsync(OrchestrationTestBed bed, string filter)
    {
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(Key, new { filter }));
        return bed.RunAsync("Search");
    }

    private static async Task SetToAskAsync(OrchestrationTestBed bed)
    {
        var connections = JsonDocument.Parse(await bed.Client.GetStringAsync("/api/mcp-client/connections")).RootElement;
        var id = connections[0].GetProperty("id").GetGuid();
        var tool = JsonDocument.Parse(await bed.Client.GetStringAsync($"/api/mcp-client/connections/{id}/tools")).RootElement[0];
        var set = await bed.Client.PutAsJsonAsync(
            $"/api/mcp-client/tools/{tool.GetProperty("id").GetGuid()}/policy",
            new { policy = "Confirm", fingerprint = tool.GetProperty("seenFingerprint").GetString() });
        set.EnsureSuccessStatusCode();
    }
}
