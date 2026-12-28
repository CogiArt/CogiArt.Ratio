// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.McpClient.Service;
using CogiArt.Ratio.Api.Domain.Constants;

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// Which stored connection is which known app (<see cref="RatioKnownApps"/>), by the MCP server name from the library's connection
/// list: the accepted server name, or before the first acceptance the server name seen at the last check. Key and display name never
/// count. Names beside an answer are taken only from the Auditus connection a setup made (<see cref="GivesNames"/>).
/// </summary>
public sealed class KnownAppConnections
{
    private readonly Dictionary<Guid, string> _apps;
    private readonly Dictionary<Guid, DictorTarget> _dictorTargets;
    private readonly HashSet<Guid> _namesFrom;

    private KnownAppConnections(Dictionary<Guid, string> apps, Dictionary<Guid, DictorTarget> dictorTargets, HashSet<Guid> namesFrom)
    {
        _namesFrom = namesFrom;
        _apps = apps;
        _dictorTargets = dictorTargets;
    }

    public static KnownAppConnections None { get; } = new([], [], []);

    /// <param name="connections">The library's connection list of this owner</param>
    public static KnownAppConnections From(IEnumerable<McpClientConnectionSummary> connections)
    {
        var apps = new Dictionary<Guid, string>();
        var dictorTargets = new Dictionary<Guid, DictorTarget>();
        var namesFrom = new HashSet<Guid>();
        foreach (var connection in connections)
        {
            var serverName = connection.AcceptedServerName ?? connection.ServerName;
            var app = RatioKnownApps.All.FirstOrDefault(known => string.Equals(known.ServerName, serverName, StringComparison.Ordinal));
            if (app.Name is not null)
            {
                apps[connection.Id] = app.Name;
            }

            if (app.Name == RatioKnownApps.Auditus && connection.MadeBySetup
                && string.Equals(connection.Key, AuditusConnection.App, StringComparison.Ordinal))
            {
                namesFrom.Add(connection.Id);
            }

            if (app.Name == RatioKnownApps.Dictor && DictorWebBase.Of(connection.BaseUrl) is { } webBase)
            {
                dictorTargets[connection.Id] = new DictorTarget(connection.Id, connection.BaseUrl, webBase);
            }
        }

        return new KnownAppConnections(apps, dictorTargets, namesFrom);
    }

    /// <summary>The known app of the connection, or null.</summary>
    public string? AppOf(Guid connectionId) => _apps.GetValueOrDefault(connectionId);

    /// <summary>A Dictor connection with a web address (<see cref="DictorWebBase"/>), or null.</summary>
    public DictorTarget? DictorTargetOf(Guid connectionId) => _dictorTargets.GetValueOrDefault(connectionId);

    /// <summary>True for the Auditus connection a setup made: the only one whose names beside an answer are taken.</summary>
    public bool GivesNames(Guid connectionId) => _namesFrom.Contains(connectionId);

    /// <summary>True when any connection is the app.</summary>
    public bool Has(string app) => _apps.ContainsValue(app);
}
