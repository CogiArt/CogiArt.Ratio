// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Domain.Constants;

/// <summary>
/// The apps Ratio is made to work with, each with the MCP server name its server reports at initialize (read from the apps' code:
/// <c>CogiArt.Dictor.Api/Domain/Constants/McpDefaults.ServerName</c> and <c>CogiArt.Auditus.Api/Domain/Constants/McpDefaults.ServerName</c>).
/// A connection counts as one of them only by that server name (the one the owner accepted, before the first acceptance the one seen
/// at the last check), never by its key or display name, which the owner chooses freely.
/// </summary>
public static class RatioKnownApps
{
    public const string Dictor = "Dictor";
    public const string Auditus = "Auditus";
    public const string DictorServerName = "cogiart-dictor";
    public const string AuditusServerName = "cogiart-auditus";

    public static readonly (string Name, string ServerName)[] All = [(Dictor, DictorServerName), (Auditus, AuditusServerName)];
}
