// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Regista.Api.Application.Memory;

/// <summary>
/// The outcome of the selection: the ranked matches within the cap, and whether more items matched than the cap allowed.
/// </summary>
/// <param name="Matches">The ranked matches, at most the cap</param>
/// <param name="Capped">True when at least one matching item did not fit</param>
public sealed record MemorySelectionResult(IReadOnlyList<MemorySelectionMatch> Matches, bool Capped);
