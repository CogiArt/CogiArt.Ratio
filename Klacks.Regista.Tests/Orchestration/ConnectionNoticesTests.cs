// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.McpClient.Run;
using Klacks.Common.Api.McpClient.Service;
using Klacks.Common.Api.McpClient.Store;
using Klacks.Regista.Api.Application.Orchestration;
using Klacks.Regista.Api.Domain.Constants;
using Shouldly;

namespace Klacks.Regista.Tests.Orchestration;

/// <summary>
/// What Regista tells the owner and the model about the apps: a known app counts as connected only when a connection's MCP server name
/// (accepted, or before the first acceptance the one seen) is the app's, never by key or display name; a stored connection is reported
/// when it is off, needs attention, has tools waiting for review or none allowed.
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
            [Summary(pen, accepted: RegistaKnownApps.PenninoServerName), Summary(mail, accepted: null, seen: RegistaKnownApps.DistillServerName)]);

        ConnectionNotices.Of(Catalog(pen, mail), apps).ShouldBeEmpty();
        apps.AppOf(pen.ConnectionId).ShouldBe(RegistaKnownApps.Pennino);
        apps.AppOf(mail.ConnectionId).ShouldBe(RegistaKnownApps.Distill);
    }

    [Test]
    public void A_connection_named_like_an_app_with_another_server_name_does_not_count()
    {
        var fake = Connection("pennino", "Pennino");
        var other = Connection("distill", "Distill");
        var apps = KnownAppConnections.From(
            [Summary(fake, accepted: "someone-else"), Summary(other, accepted: "Klacks-Distill")]);

        ConnectionNotices.Of(Catalog(fake, other), apps).ShouldBe(
        [
            new ConnectionNotice(ConnectionNoticeKind.NotConnected, RegistaKnownApps.Pennino),
            new ConnectionNotice(ConnectionNoticeKind.NotConnected, RegistaKnownApps.Distill),
        ]);
    }

    [Test]
    public void The_accepted_server_name_wins_over_the_one_seen_last()
    {
        var changed = Connection("p", "P");

        KnownAppConnections.From([Summary(changed, accepted: RegistaKnownApps.PenninoServerName, seen: "other")])
            .AppOf(changed.ConnectionId).ShouldBe(RegistaKnownApps.Pennino);
        KnownAppConnections.From([Summary(changed, accepted: "other", seen: RegistaKnownApps.PenninoServerName)])
            .AppOf(changed.ConnectionId).ShouldBeNull();
    }

    [Test]
    public void Each_problem_of_a_connection_is_named()
    {
        var connections = new[]
        {
            Connection("pennino", "Pennino", enabled: false),
            Connection("distill", "Distill", status: McpClientConnectionStatus.Unreachable),
            Connection("other", "Other", pendingReview: 2),
            Connection("empty", "Empty", accepted: 0),
        };
        var apps = KnownAppConnections.From(
            [Summary(connections[0], RegistaKnownApps.PenninoServerName), Summary(connections[1], RegistaKnownApps.DistillServerName)]);

        ConnectionNotices.Of(Catalog(connections), apps).ShouldBe(
        [
            new ConnectionNotice(ConnectionNoticeKind.Disabled, "Pennino"),
            new ConnectionNotice(ConnectionNoticeKind.NeedsAttention, "Distill"),
            new ConnectionNotice(ConnectionNoticeKind.ToolsAwaitReview, "Other"),
            new ConnectionNotice(ConnectionNoticeKind.NoUsableTools, "Empty"),
        ]);
    }

    [Test]
    public void A_changed_server_needs_attention_and_the_prompt_names_the_missing_app()
    {
        var pennino = Connection("pennino", "Pennino", serverChanged: true);
        var catalog = Catalog(pennino);
        var notices = ConnectionNotices.Of(catalog, KnownAppConnections.From([Summary(pennino, RegistaKnownApps.PenninoServerName)]));

        notices.ShouldBe([new ConnectionNotice(ConnectionNoticeKind.NotConnected, "Distill"), new ConnectionNotice(ConnectionNoticeKind.NeedsAttention, "Pennino")]);
        OrchestrationSystemPrompt.Build(catalog, notices, [], string.Empty).ShouldContain("- Distill: not connected");
    }

    private static McpClientCatalog Catalog(params McpClientConnectionState[] connections) => new([], connections);

    private static McpClientConnectionState Connection(
        string key, string name, bool enabled = true, McpClientConnectionStatus status = McpClientConnectionStatus.Ok, bool serverChanged = false,
        int accepted = 1, int pendingReview = 0) =>
        new(Guid.NewGuid(), key, name, enabled, status, serverChanged, accepted, pendingReview);

    internal static McpClientConnectionSummary Summary(McpClientConnectionState connection, string? accepted, string? seen = null) =>
        new(
            connection.ConnectionId, connection.Key, connection.Name, "http://127.0.0.1:1/mcp", "abcd", DateTime.UtcNow, connection.Enabled,
            seen ?? accepted, null, accepted, null, false, null, null, null, connection.Status, new McpClientToolCounts(1, 0, 0, 0, 0));
}
