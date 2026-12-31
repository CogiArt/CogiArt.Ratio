// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// The app behind a note with an address, as its connection stood when the run started.
/// </summary>
/// <param name="ConnectionId">The connection</param>
/// <param name="ServerName">The MCP server name the connection must still be accepted under</param>
/// <param name="Address">The stored address of the connection</param>
/// <param name="WebBase">The web address derived from it (<see cref="AppWebBase"/>)</param>
public sealed record AppTarget(Guid ConnectionId, string ServerName, string Address, string WebBase);
