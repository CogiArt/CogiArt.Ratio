// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.McpClient.Run;
using CogiArt.Common.Api.McpClient.Service;
using CogiArt.Common.Api.McpClient.Store;
using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Domain.Constants;
using Shouldly;

namespace CogiArt.Ratio.Tests.Orchestration;

/// <summary>
/// What Ratio tells the owner and the model about the apps: a known app counts as connected only when a connection's MCP server name
/// (accepted, or before the first acceptance the one seen) is the app's, never by key or display name; a stored connection is reported
/// when it is off, not reachable at the last check, needs attention, has tools waiting for review or none allowed.
/// </summary>
[TestFixture]
public class ConnectionNoticesTests
{
    [Test]
    public void A_known_app_is_matched_by_its_server_name_whatever_the_key_and_name()
    {
        var pen = Connection("pen", "Mein Schreiber");
        var mail = Connection("mail", "Mail");
        var apps = KnownAppConnections.From(
            [Summary(pen, accepted: RatioKnownApps.DictorServerName), Summary(mail, accepted: null, seen: RatioKnownApps.AuditusServerName)]);

        ConnectionNotices.Of(Catalog(pen, mail), apps).ShouldBe([new ConnectionNotice(ConnectionNoticeKind.NotConnected, RatioKnownApps.Visus)]);
        apps.AppOf(pen.ConnectionId).ShouldBe(RatioKnownApps.Dictor);
        apps.AppOf(mail.ConnectionId).ShouldBe(RatioKnownApps.Auditus);
    }

    [Test]
    public void A_connection_named_like_an_app_with_another_server_name_does_not_count()
    {
        var fake = Connection("dictor", "Dictor");
        var other = Connection("auditus", "Auditus");
        var apps = KnownAppConnections.From(
            [Summary(fake, accepted: "someone-else"), Summary(other, accepted: "CogiArt-Auditus")]);

        ConnectionNotices.Of(Catalog(fake, other), apps).ShouldBe(
        [
            new ConnectionNotice(ConnectionNoticeKind.NotConnected, RatioKnownApps.Dictor),
            new ConnectionNotice(ConnectionNoticeKind.NotConnected, RatioKnownApps.Auditus),
            new ConnectionNotice(ConnectionNoticeKind.NotConnected, RatioKnownApps.Visus),
        ]);
    }

    [Test]
    public void The_accepted_server_name_wins_over_the_one_seen_last()
    {
        var changed = Connection("p", "P");

        KnownAppConnections.From([Summary(changed, accepted: RatioKnownApps.DictorServerName, seen: "other")])
            .AppOf(changed.ConnectionId).ShouldBe(RatioKnownApps.Dictor);
        KnownAppConnections.From([Summary(changed, accepted: "other", seen: RatioKnownApps.DictorServerName)])
            .AppOf(changed.ConnectionId).ShouldBeNull();
    }

    [Test]
    public void Each_problem_of_a_connection_is_named()
    {
        var connections = new[]
        {
            Connection("dictor", "Dictor", enabled: false),
            Connection("auditus", "Auditus", status: McpClientConnectionStatus.Unreachable),
            Connection("other", "Other", pendingReview: 2),
            Connection("empty", "Empty", accepted: 0),
        };
        var apps = KnownAppConnections.From(
            [Summary(connections[0], RatioKnownApps.DictorServerName), Summary(connections[1], RatioKnownApps.AuditusServerName)]);

        ConnectionNotices.Of(Catalog(connections), apps).ShouldBe(
        [
            new ConnectionNotice(ConnectionNoticeKind.NotConnected, RatioKnownApps.Visus),
            new ConnectionNotice(ConnectionNoticeKind.Disabled, "Dictor"),
            new ConnectionNotice(ConnectionNoticeKind.NotReachable, "Auditus"),
            new ConnectionNotice(ConnectionNoticeKind.ToolsAwaitReview, "Other"),
            new ConnectionNotice(ConnectionNoticeKind.NoUsableTools, "Empty"),
        ]);
    }

    [Test]
    public void A_changed_server_needs_attention_and_the_prompt_names_the_missing_app()
    {
        var dictor = Connection("dictor", "Dictor", serverChanged: true);
        var catalog = Catalog(dictor);
        var notices = ConnectionNotices.Of(catalog, KnownAppConnections.From([Summary(dictor, RatioKnownApps.DictorServerName)]));

        notices.ShouldBe(
        [
            new ConnectionNotice(ConnectionNoticeKind.NotConnected, "Auditus"), new ConnectionNotice(ConnectionNoticeKind.NotConnected, "Visus"),
            new ConnectionNotice(ConnectionNoticeKind.NeedsAttention, "Dictor"),
        ]);
        OrchestrationSystemPrompt.Build(catalog, notices, [], string.Empty).ShouldContain("- Auditus: not connected");
    }

    private static McpClientCatalog Catalog(params McpClientConnectionState[] connections) => new([], connections);

    private static McpClientConnectionState Connection(
        string key, string name, bool enabled = true, McpClientConnectionStatus status = McpClientConnectionStatus.Ok, bool serverChanged = false,
        int accepted = 1, int pendingReview = 0) =>
        new(Guid.NewGuid(), key, name, enabled, status, serverChanged, accepted, pendingReview);

    internal static McpClientConnectionSummary Summary(McpClientConnectionState connection, string? accepted, string? seen = null) =>
        new(
            connection.ConnectionId, connection.Key, connection.Name, "http://127.0.0.1:1/mcp", "abcd", DateTime.UtcNow, connection.Enabled,
            seen ?? accepted, null, accepted, null, false, null, null, null, connection.Status, new McpClientToolCounts(1, 0, 0, 0, 0), true, null);
}
