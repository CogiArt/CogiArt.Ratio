// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// One connection whose tool result, containing text, the model of a conversation was given.
/// </summary>
/// <param name="Connection">The connection's name as the owner gave it</param>
/// <param name="Date">The one date the result carried, normalised by Ratio (<see cref="ResultDate"/>), or null</param>
public sealed record ForeignSource(string Connection, string? Date);
