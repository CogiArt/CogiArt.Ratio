// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.McpClient.Run;
using CogiArt.Common.Api.McpClient.Store;
using CogiArt.Ratio.Api.Domain.Constants;

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// Works out from the catalogue what the owner is missing: every known app (<see cref="RatioKnownApps"/>) without a connection whose MCP
/// server name is the app's (<see cref="KnownAppConnections"/>), and for every stored connection whether it is off, did not answer, needs attention (last
/// check not Ok or server changed), has tools waiting for review, or has no usable tool.
/// </summary>
public static class ConnectionNotices
{
    /// <summary>The notices; a missing Visus gives none, because it is connected on the server and not in the settings the notice points to.</summary>
    /// <param name="catalog">The library's catalogue of this owner</param>
    /// <param name="apps">Which connection is which known app</param>
    /// <param name="waiting">The waiting tools by connection, of <see cref="WaitingToolReader"/>; null names none</param>
    public static IReadOnlyList<ConnectionNotice> Of(
        McpClientCatalog catalog, KnownAppConnections apps, IReadOnlyDictionary<Guid, IReadOnlyList<WaitingTool>>? waiting = null)
    {
        var notices = RatioKnownApps.All
            .Where(app => app.Name != RatioKnownApps.Visus)
            .Where(app => !apps.Has(app.Name))
            .Select(app => new ConnectionNotice(ConnectionNoticeKind.NotConnected, app.Name))
            .ToList();
        foreach (var connection in catalog.Connections)
        {
            if (Notice(connection) is { } kind)
            {
                notices.Add(kind == ConnectionNoticeKind.ToolsAwaitReview
                    && waiting?.GetValueOrDefault(connection.ConnectionId) is { Count: > 0 } tools
                        ? new ConnectionNotice(kind, connection.Name, tools, connection.ConnectionId)
                        : new ConnectionNotice(kind, connection.Name));
            }
        }

        return notices;
    }

    /// <summary>True when the weather of a Visus connection waits for the owner, so the run has none although Visus is connected.</summary>
    /// <param name="notices">The notices</param>
    /// <param name="apps">Which connection is which known app</param>
    public static bool WeatherWaits(IEnumerable<ConnectionNotice> notices, KnownAppConnections apps) =>
        notices.Any(notice => notice.ConnectionId is { } id && apps.AppOf(id) == RatioKnownApps.Visus
            && notice.Tools!.Any(tool => tool.Name == VisusConnection.GetWeather));

    private static ConnectionNoticeKind? Notice(McpClientConnectionState connection)
    {
        if (!connection.Enabled)
        {
            return ConnectionNoticeKind.Disabled;
        }

        if (!connection.ServerChanged && connection.Status is McpClientConnectionStatus.Unreachable or McpClientConnectionStatus.Timeout)
        {
            return ConnectionNoticeKind.NotReachable;
        }

        if (connection.ServerChanged || connection.Status != McpClientConnectionStatus.Ok)
        {
            return ConnectionNoticeKind.NeedsAttention;
        }

        if (connection.PendingReviewTools > 0)
        {
            return ConnectionNoticeKind.ToolsAwaitReview;
        }

        return connection.AcceptedTools == 0 ? ConnectionNoticeKind.NoUsableTools : null;
    }
}
