// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Regista.Api.Application.Orchestration;

namespace Klacks.Regista.Api.Application.Memory;

/// <summary>
/// What a pass came to: Done or NotNoted, the candidates offered under the run (pasted-command cards first, then at most two
/// proposals), the items the owner's command stored, and whether a command was refused because the memory is full.
/// </summary>
public sealed record MemoryPassResult(
    RunMemoryState State, IReadOnlyList<MemoryCandidateView> Offered, IReadOnlyList<MemoryItemView> Stored, bool CapReached);
