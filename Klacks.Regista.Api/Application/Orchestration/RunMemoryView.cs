// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Regista.Api.Application.Memory;

namespace Klacks.Regista.Api.Application.Orchestration;

/// <summary>
/// The memory part of a run's view: the state, the items that were active in the run, the candidates offered under it (at most two
/// proposals per conversation, plus the cards of pasted commands), the items stored directly by the owner's command in it (undo and
/// change), whether a command was refused because the memory is full, and the hints that a stored command may contradict an item that
/// stays active.
/// </summary>
public sealed record RunMemoryView(
    RunMemoryState State, IReadOnlyList<ActiveItemView> ActiveItems, IReadOnlyList<MemoryCandidateView> Offered,
    IReadOnlyList<MemoryItemView> Stored, bool CapReached, IReadOnlyList<MemoryContradictionView> MayContradict);
