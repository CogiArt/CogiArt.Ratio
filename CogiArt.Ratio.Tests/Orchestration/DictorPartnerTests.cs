// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Mcp.Tokens;
using CogiArt.Common.Api.McpClient.Service;
using CogiArt.Common.Api.McpClient.Store;
using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Ratio.Tests.Orchestration;

/// <summary>
/// A setup that connects Ratio to Dictor: the reading tools run without asking, so Ratio waits for a writing job by itself; the writing
/// ones ask every time, a tool that is not listed stays off, and Dictor counts as passing things on.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed class DictorPartnerTests
{
    private static readonly TimeSpan TokenLifetime = TimeSpan.FromDays(90);

    [Test]
    public async Task The_setup_allows_reading_and_lets_writing_ask()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        await using var peer = await FakeAppPeer.StartAsync();
        await using var scope = bed.Factory.Services.CreateAsyncScope();
        var secret = new McpTokenRenewal(Guid.NewGuid(), FakeAppPeer.Token[^4..], DateTime.UtcNow + TokenLifetime, FakeAppPeer.Token);

        var result = await scope.ServiceProvider.GetRequiredService<McpClientSetupService>()
            .PairAsync(DictorConnection.App, peer.BaseUrl, secret, again: false, CancellationToken.None);

        result.Outcome.ShouldBe(McpClientSetupOutcome.Ready);
        var context = scope.ServiceProvider.GetRequiredService<RatioDbContext>();
        (await context.Set<McpClientConnection>().AsNoTracking().SingleAsync()).ReachesOutside.ShouldBe(true);
        var policies = await context.Set<McpClientTool>().AsNoTracking().ToDictionaryAsync(tool => tool.Name, tool => tool.Policy);
        policies.Where(tool => tool.Value == McpClientToolPolicy.Allowed).Select(tool => tool.Key)
            .ShouldBe(DictorConnection.ReadingTools, ignoreOrder: true);
        policies.Where(tool => tool.Value == McpClientToolPolicy.Confirm).Select(tool => tool.Key)
            .ShouldBe(DictorJobProtocol.WriteTools, ignoreOrder: true);
        policies[FakeAppPeer.ListTool].ShouldBe(McpClientToolPolicy.Off);
        peer.CalledTools.ShouldBeEmpty();
    }
}
