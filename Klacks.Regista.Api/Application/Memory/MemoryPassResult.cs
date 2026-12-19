// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Regista.Api.Application.Orchestration;

namespace Klacks.Regista.Api.Application.Memory;

/// <summary>
/// What a pass came to: Done or NotNoted, the candidates offered under the run (pasted-command cards first, then at most two
/// proposals), the items the owner's command stored, whether a command was refused because the memory is full, and the hints that a
/// stored command may contradict an item that stays active. Incomplete is true when the pass failed after it had already stored an
/// item or written a waiting card or proposal: what is listed stays, the rest of the conversation was not checked. CommandDiscarded is true when a command entry was discarded as unusable although something else was noted in the same pass (the state is Done); it stays false when the state is NotNoted.
/// </summary>
public sealed record MemoryPassResult(
    RunMemoryState State, IReadOnlyList<MemoryCandidateView> Offered, IReadOnlyList<MemoryItemView> Stored, bool CapReached,
    IReadOnlyList<MemoryContradictionView> MayContradict,
    bool Incomplete = false,
    bool CommandDiscarded = false);
