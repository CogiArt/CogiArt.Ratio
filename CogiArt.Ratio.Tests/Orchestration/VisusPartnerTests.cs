// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Mcp.Tokens;
using CogiArt.Common.Api.McpClient.Service;
using CogiArt.Common.Api.McpClient.Store;
using CogiArt.Ratio.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Ratio.Tests.Orchestration;

/// <summary>
/// A setup that connects Ratio to Visus: the weather and the warnings run without asking, the search asks, a further tool Visus offers stays off, and the connection counts
/// as passing things on, so any later tool with input asks once foreign text is in the conversation.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed class VisusPartnerTests
{
    private const string App = "visus";
    private const string Search = "search_web";
    private const string LaterTool = "search_places";
    private static readonly TimeSpan TokenLifetime = TimeSpan.FromDays(90);

    [Test]
    public async Task The_setup_allows_the_weather_and_the_warnings_lets_the_search_ask_and_counts_visus_as_passing_things_on()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        await using var peer = await FakeAppPeer.StartAsync("cogiart-visus", ["get_weather", Search, "get_warnings", LaterTool], FakeAppPeer.NoInputSchema);
        await using var scope = bed.Factory.Services.CreateAsyncScope();
        var secret = new McpTokenRenewal(Guid.NewGuid(), FakeAppPeer.Token[^4..], DateTime.UtcNow + TokenLifetime, FakeAppPeer.Token);

        var result = await scope.ServiceProvider.GetRequiredService<McpClientSetupService>()
            .PairAsync(App, peer.BaseUrl, secret, again: false, CancellationToken.None);

        result.Outcome.ShouldBe(McpClientSetupOutcome.Ready);
        var context = scope.ServiceProvider.GetRequiredService<RatioDbContext>();
        (await context.Set<McpClientConnection>().AsNoTracking().SingleAsync()).ReachesOutside.ShouldBe(true);
        var policies = await context.Set<McpClientTool>().AsNoTracking().ToDictionaryAsync(tool => tool.Name, tool => tool.Policy);
        policies["get_weather"].ShouldBe(McpClientToolPolicy.Allowed);
        policies["get_warnings"].ShouldBe(McpClientToolPolicy.Allowed);
        policies[Search].ShouldBe(McpClientToolPolicy.Confirm);
        policies[LaterTool].ShouldBe(McpClientToolPolicy.Off);
        peer.CalledTools.ShouldBeEmpty();
    }

    [Test]
    public async Task A_visus_without_the_search_right_still_gets_the_weather()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        await using var peer = await FakeAppPeer.StartAsync("cogiart-visus", ["get_weather"], FakeAppPeer.NoInputSchema);
        await using var scope = bed.Factory.Services.CreateAsyncScope();
        var secret = new McpTokenRenewal(Guid.NewGuid(), FakeAppPeer.Token[^4..], DateTime.UtcNow + TokenLifetime, FakeAppPeer.Token);

        var result = await scope.ServiceProvider.GetRequiredService<McpClientSetupService>()
            .PairAsync(App, peer.BaseUrl, secret, again: false, CancellationToken.None);

        result.Outcome.ShouldBe(McpClientSetupOutcome.ToolsOpen);
        var context = scope.ServiceProvider.GetRequiredService<RatioDbContext>();
        (await context.Set<McpClientTool>().AsNoTracking().SingleAsync()).Policy.ShouldBe(McpClientToolPolicy.Allowed);
    }
}
