// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// The Dictor a draft was written in, as its connection stood when the run started.
/// </summary>
/// <param name="ConnectionId">The connection</param>
/// <param name="Address">The stored address of the connection</param>
/// <param name="WebBase">The web address derived from it (<see cref="DictorWebBase"/>)</param>
public sealed record DictorTarget(Guid ConnectionId, string Address, string WebBase);
