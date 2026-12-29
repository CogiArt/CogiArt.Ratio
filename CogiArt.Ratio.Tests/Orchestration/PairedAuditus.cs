// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Mcp.Tokens;
using CogiArt.Common.Api.McpClient.Service;
using CogiArt.Ratio.Api.Domain.Constants;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Protocol;
using Shouldly;

namespace CogiArt.Ratio.Tests.Orchestration;

/// <summary>A fake Auditus, connected the way the setup connects the real one.</summary>
internal static class PairedAuditus
{
    private static readonly TimeSpan TokenLifetime = TimeSpan.FromDays(90);

    /// <param name="bed">The test host</param>
    /// <param name="onCall">What the fake answers</param>
    internal static async Task<FakeAppPeer> PairAsync(OrchestrationTestBed bed, Func<CallToolRequestParams, CallToolResult> onCall)
    {
        var peer = await FakeAppPeer.StartAsync(RatioKnownApps.AuditusServerName, [.. AuditusConnection.Tools]);
        peer.OnCall = onCall;
        await using var scope = bed.Factory.Services.CreateAsyncScope();
        var secret = new McpTokenRenewal(Guid.NewGuid(), FakeAppPeer.Token[^4..], DateTime.UtcNow + TokenLifetime, FakeAppPeer.Token);
        var result = await scope.ServiceProvider.GetRequiredService<McpClientSetupService>()
            .PairAsync(AuditusConnection.App, peer.BaseUrl, secret, again: false, CancellationToken.None);
        result.Outcome.ShouldBe(McpClientSetupOutcome.Ready);
        return peer;
    }
}
