// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Regista.Api.Application.Memory;

/// <summary>
/// What the memory page shows: every item (active and withdrawn), the waiting and rejected candidates, and the counts.
/// </summary>
public sealed record MemoryOverview(IReadOnlyList<MemoryItemView> Items, IReadOnlyList<MemoryCandidateView> Candidates, MemoryCounts Counts);
