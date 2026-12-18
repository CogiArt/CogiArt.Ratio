// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.McpClient.Service;
using Klacks.Regista.Api.Domain.Constants;

namespace Klacks.Regista.Api.Application.Orchestration;

/// <summary>
/// Which stored connection is which known app (<see cref="RegistaKnownApps"/>), by the MCP server name from the library's connection
/// list: the accepted server name, or before the first acceptance the server name seen at the last check. Key and display name never
/// count.
/// </summary>
public sealed class KnownAppConnections
{
    private readonly Dictionary<Guid, string> _apps;

    private KnownAppConnections(Dictionary<Guid, string> apps) => _apps = apps;

    public static KnownAppConnections None { get; } = new([]);

    /// <param name="connections">The library's connection list of this owner</param>
    public static KnownAppConnections From(IEnumerable<McpClientConnectionSummary> connections)
    {
        var apps = new Dictionary<Guid, string>();
        foreach (var connection in connections)
        {
            var serverName = connection.AcceptedServerName ?? connection.ServerName;
            var app = RegistaKnownApps.All.FirstOrDefault(known => string.Equals(known.ServerName, serverName, StringComparison.Ordinal));
            if (app.Name is not null)
            {
                apps[connection.Id] = app.Name;
            }
        }

        return new KnownAppConnections(apps);
    }

    /// <summary>The known app of the connection, or null.</summary>
    public string? AppOf(Guid connectionId) => _apps.GetValueOrDefault(connectionId);

    /// <summary>True when any connection is the app.</summary>
    public bool Has(string app) => _apps.ContainsValue(app);
}
