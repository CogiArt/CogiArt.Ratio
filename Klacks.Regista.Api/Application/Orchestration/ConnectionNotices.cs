// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.McpClient.Run;
using Klacks.Common.Api.McpClient.Store;
using Klacks.Regista.Api.Domain.Constants;

namespace Klacks.Regista.Api.Application.Orchestration;

/// <summary>
/// Works out from the catalogue what the owner is missing: every known app (<see cref="RegistaKnownApps"/>) without a connection whose key
/// or name contains its name, and for every stored connection whether it is off, needs attention (last check not Ok or server changed),
/// has tools waiting for review, or has no usable tool.
/// </summary>
public static class ConnectionNotices
{
    /// <param name="catalog">The library's catalogue of this owner</param>
    public static IReadOnlyList<ConnectionNotice> Of(McpClientCatalog catalog)
    {
        var notices = RegistaKnownApps.All
            .Where(app => !catalog.Connections.Any(connection => Names(connection, app)))
            .Select(app => new ConnectionNotice(ConnectionNoticeKind.NotConnected, app))
            .ToList();
        foreach (var connection in catalog.Connections)
        {
            if (Notice(connection) is { } kind)
            {
                notices.Add(new ConnectionNotice(kind, connection.Name));
            }
        }

        return notices;
    }

    private static bool Names(McpClientConnectionState connection, string app) =>
        connection.Key.Contains(app, StringComparison.OrdinalIgnoreCase) || connection.Name.Contains(app, StringComparison.OrdinalIgnoreCase);

    private static ConnectionNoticeKind? Notice(McpClientConnectionState connection)
    {
        if (!connection.Enabled)
        {
            return ConnectionNoticeKind.Disabled;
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
