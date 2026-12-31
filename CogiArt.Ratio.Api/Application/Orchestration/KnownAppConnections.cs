// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.McpClient.Service;
using CogiArt.Ratio.Api.Domain.Constants;

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// Which stored connection is which known app (<see cref="RatioKnownApps"/>), by the MCP server name from the library's connection
/// list: the accepted server name, or before the first acceptance the server name seen at the last check. Key and display name never
/// count. A connection is one of Ratio's own (<see cref="MadeOwn"/>) only when a setup made it under that app's key; names beside an
/// answer are taken only from the Auditus one (<see cref="GivesNames"/>).
/// </summary>
public sealed class KnownAppConnections
{
    private readonly Dictionary<Guid, string> _apps;
    private readonly Dictionary<Guid, AppTarget> _targets;
    private readonly HashSet<Guid> _namesFrom;
    private readonly HashSet<Guid> _own;

    private KnownAppConnections(Dictionary<Guid, string> apps, Dictionary<Guid, AppTarget> targets, HashSet<Guid> namesFrom, HashSet<Guid> own)
    {
        _own = own;
        _namesFrom = namesFrom;
        _apps = apps;
        _targets = targets;
    }

    public static KnownAppConnections None { get; } = new([], [], [], []);

    /// <param name="connections">The library's connection list of this owner</param>
    public static KnownAppConnections From(IEnumerable<McpClientConnectionSummary> connections)
    {
        var apps = new Dictionary<Guid, string>();
        var targets = new Dictionary<Guid, AppTarget>();
        var namesFrom = new HashSet<Guid>();
        var own = new HashSet<Guid>();
        foreach (var connection in connections)
        {
            var serverName = connection.AcceptedServerName ?? connection.ServerName;
            var app = RatioKnownApps.All.FirstOrDefault(known => string.Equals(known.ServerName, serverName, StringComparison.Ordinal));
            if (app.Name is not null)
            {
                apps[connection.Id] = app.Name;
            }

            if (app.Name is not null && connection.MadeBySetup
                && string.Equals(connection.Key, SetupKeyOf(app.Name), StringComparison.Ordinal))
            {
                own.Add(connection.Id);
                if (app.Name == RatioKnownApps.Auditus)
                {
                    namesFrom.Add(connection.Id);
                }
            }

            if (app.Name is RatioKnownApps.Dictor or RatioKnownApps.Auditus && own.Contains(connection.Id)
                && AppWebBase.Of(connection.BaseUrl) is { } webBase)
            {
                targets[connection.Id] = new AppTarget(connection.Id, app.ServerName, connection.BaseUrl, webBase);
            }
        }

        return new KnownAppConnections(apps, targets, namesFrom, own);
    }

    /// <summary>The known app of the connection, or null.</summary>
    public string? AppOf(Guid connectionId) => _apps.GetValueOrDefault(connectionId);

    /// <summary>A Dictor connection a setup made with a web address (<see cref="AppWebBase"/>), or null.</summary>
    public AppTarget? DictorTargetOf(Guid connectionId) => TargetOf(connectionId, RatioKnownApps.Dictor);

    /// <summary>An Auditus connection a setup made with a web address (<see cref="AppWebBase"/>), or null.</summary>
    public AppTarget? AuditusTargetOf(Guid connectionId) => TargetOf(connectionId, RatioKnownApps.Auditus);

    private AppTarget? TargetOf(Guid connectionId, string app) =>
        AppOf(connectionId) == app ? _targets.GetValueOrDefault(connectionId) : null;

    /// <summary>True for a connection a setup made as one of Ratio's apps, whatever the other side reports otherwise.</summary>
    public bool MadeOwn(Guid connectionId) => _own.Contains(connectionId);

    /// <summary>True for the Auditus connection a setup made: the only one whose names beside an answer are taken.</summary>
    public bool GivesNames(Guid connectionId) => _namesFrom.Contains(connectionId);

    /// <summary>True when any connection is the app.</summary>
    public bool Has(string app) => _apps.ContainsValue(app);

    private static string SetupKeyOf(string app) => app switch
    {
        RatioKnownApps.Dictor => DictorConnection.App,
        RatioKnownApps.Auditus => AuditusConnection.App,
        _ => VisusConnection.App,
    };
}
