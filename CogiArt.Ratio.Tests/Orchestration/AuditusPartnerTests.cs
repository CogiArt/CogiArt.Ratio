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
/// A setup that connects Ratio to Auditus: exactly the tools of the fixed list run without asking, a further one Auditus offers stays off, and as
/// long as nothing is connected the declared partner leaves no trace.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed class AuditusPartnerTests
{
    private const string ReadinessPath = "/api/readiness";
    private const string AuditusName = "Auditus";
    private const string TwelfthTool = "read_something_new";
    private static readonly TimeSpan TokenLifetime = TimeSpan.FromDays(90);

    [Test]
    public async Task The_setup_allows_the_eleven_reading_tools_and_leaves_a_twelfth_off()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        await using var peer = await FakeAppPeer.StartAsync(RatioKnownApps.AuditusServerName, [.. AuditusConnection.Tools, TwelfthTool]);
        await using var scope = bed.Factory.Services.CreateAsyncScope();
        var secret = new McpTokenRenewal(
            Guid.NewGuid(), FakeAppPeer.Token[^4..], DateTime.UtcNow + TokenLifetime, FakeAppPeer.Token);

        var result = await scope.ServiceProvider.GetRequiredService<McpClientSetupService>()
            .PairAsync(AuditusConnection.App, peer.BaseUrl, secret, again: false, CancellationToken.None);

        result.Outcome.ShouldBe(McpClientSetupOutcome.Ready);
        var context = scope.ServiceProvider.GetRequiredService<RatioDbContext>();
        var connection = await context.Set<McpClientConnection>().AsNoTracking().SingleAsync();
        connection.Key.ShouldBe(AuditusConnection.App);
        connection.ReachesOutside.ShouldBe(false);
        var tools = await context.Set<McpClientTool>().AsNoTracking().ToListAsync();
        tools.Where(tool => tool.Policy == McpClientToolPolicy.Allowed).Select(tool => tool.Name).ShouldBe(AuditusConnection.Tools, ignoreOrder: true);
        var twelfth = tools.Single(tool => tool.Name == TwelfthTool);
        twelfth.Policy.ShouldBe(McpClientToolPolicy.Off);
        twelfth.AcceptedFingerprint.ShouldBeNull();
        peer.CalledTools.ShouldBeEmpty();
    }

    [Test]
    public async Task After_the_setup_the_running_service_no_longer_says_that_Auditus_is_missing()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        await using var peer = await FakeAppPeer.StartAsync(RatioKnownApps.AuditusServerName, [.. AuditusConnection.Tools]);
        (await bed.Client.GetStringAsync(ReadinessPath)).ShouldContain(AuditusName);
        await using var scope = bed.Factory.Services.CreateAsyncScope();
        var secret = new McpTokenRenewal(
            Guid.NewGuid(), FakeAppPeer.Token[^4..], DateTime.UtcNow + TokenLifetime, FakeAppPeer.Token);

        await scope.ServiceProvider.GetRequiredService<McpClientSetupService>()
            .PairAsync(AuditusConnection.App, peer.BaseUrl, secret, again: false, CancellationToken.None);

        (await bed.Client.GetStringAsync(ReadinessPath)).ShouldNotContain(AuditusName);
    }

    [Test]
    public async Task A_declared_app_without_a_connection_leaves_no_trace()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        await using var scope = bed.Factory.Services.CreateAsyncScope();
        var setup = scope.ServiceProvider.GetRequiredService<McpClientSetupService>();

        (await setup.AcceptToolsAsync(AuditusConnection.App, CancellationToken.None)).Outcome.ShouldBe(McpClientSetupOutcome.NotPaired);
        (await setup.CheckRenewalAsync(AuditusConnection.App, CancellationToken.None)).ShouldBe(McpClientRenewalNeed.NotPaired);

        (await setup.RefusedAsync(AuditusConnection.App, CancellationToken.None)).ShouldBeFalse();
        var context = scope.ServiceProvider.GetRequiredService<RatioDbContext>();
        (await context.Set<McpClientConnection>().AnyAsync()).ShouldBeFalse();
        (await context.Set<McpClientTool>().AnyAsync()).ShouldBeFalse();
    }
}
