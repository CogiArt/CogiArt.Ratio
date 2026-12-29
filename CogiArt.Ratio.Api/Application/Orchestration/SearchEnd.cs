// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>How a search ended: the line the owner gets and, for results, their sources.</summary>
/// <param name="Line">The kind of the line</param>
/// <param name="Sources">The sources of the results, or null</param>
public sealed record SearchEnd(CallLineKind Line, IReadOnlyList<SearchSource>? Sources);
