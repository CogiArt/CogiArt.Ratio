// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>How a reading of the warnings ended: the line the owner gets and, for a checked list, the list.</summary>
/// <param name="Line">The kind of the line</param>
/// <param name="Warnings">The checked list, or null</param>
public sealed record WarningsEnd(CallLineKind Line, OfficialWarnings? Warnings);
