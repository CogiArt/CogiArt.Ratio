// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Regista.Api.Application.Memory;

/// <summary>
/// What the memory page shows: every item (active and withdrawn), the waiting and rejected candidates, the counts, and the expired
/// candidates (listed apart so the owner can delete what they may still hold of a pasted text).
/// </summary>
public sealed record MemoryOverview(
    IReadOnlyList<MemoryItemView> Items, IReadOnlyList<MemoryCandidateView> Candidates, MemoryCounts Counts, IReadOnlyList<MemoryCandidateView> Expired);
