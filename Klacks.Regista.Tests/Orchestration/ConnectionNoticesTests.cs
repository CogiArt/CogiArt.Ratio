// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Klacks.Common.Api.McpClient.Run;
using Klacks.Common.Api.McpClient.Store;
using Klacks.Regista.Api.Application.Orchestration;
using Shouldly;

namespace Klacks.Regista.Tests.Orchestration;

/// <summary>
/// What Regista tells the owner and the model about the apps: a known app counts as connected when a connection's key or name contains
/// its name; a stored connection is reported when it is off, needs attention, has tools waiting for review or none allowed.
/// </summary>
[TestFixture]
public class ConnectionNoticesTests
{
    [Test]
    public void A_known_app_is_matched_by_key_or_name()
    {
        var catalog = Catalog(Connection("pen", "Mein Pennino"), Connection("distill", "Mail"));

        ConnectionNotices.Of(catalog).ShouldBeEmpty();
    }

    [Test]
    public void Each_problem_of_a_connection_is_named()
    {
        var catalog = Catalog(
            Connection("pennino", "Pennino", enabled: false),
            Connection("distill", "Distill", status: McpClientConnectionStatus.Unreachable),
            Connection("other", "Other", pendingReview: 2),
            Connection("empty", "Empty", accepted: 0));

        ConnectionNotices.Of(catalog).ShouldBe(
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
        var catalog = Catalog(Connection("pennino", "Pennino", serverChanged: true));
        var notices = ConnectionNotices.Of(catalog);

        notices.ShouldBe([new ConnectionNotice(ConnectionNoticeKind.NotConnected, "Distill"), new ConnectionNotice(ConnectionNoticeKind.NeedsAttention, "Pennino")]);
        OrchestrationSystemPrompt.Build(catalog, notices).ShouldContain("- Distill: not connected");
    }

    private static McpClientCatalog Catalog(params McpClientConnectionState[] connections) => new([], connections);

    private static McpClientConnectionState Connection(
        string key, string name, bool enabled = true, McpClientConnectionStatus status = McpClientConnectionStatus.Ok, bool serverChanged = false,
        int accepted = 1, int pendingReview = 0) =>
        new(Guid.NewGuid(), key, name, enabled, status, serverChanged, accepted, pendingReview);
}
