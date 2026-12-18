// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Regista.Api.Domain.Constants;

/// <summary>
/// The apps Regista is made to work with, each with the MCP server name its server reports at initialize (read from the apps' code:
/// <c>Klacks.Pennino.Api/Domain/Constants/McpDefaults.ServerName</c> and <c>Klacks.Distill.Api/Domain/Constants/McpDefaults.ServerName</c>).
/// A connection counts as one of them only by that server name (the one the owner accepted, before the first acceptance the one seen
/// at the last check), never by its key or display name, which the owner chooses freely.
/// </summary>
public static class RegistaKnownApps
{
    public const string Pennino = "Pennino";
    public const string Distill = "Distill";
    public const string PenninoServerName = "klacks-pennino";
    public const string DistillServerName = "klacks-distill";

    public static readonly (string Name, string ServerName)[] All = [(Pennino, PenninoServerName), (Distill, DistillServerName)];
}
