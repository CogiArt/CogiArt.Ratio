// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Regista.Api.Application.Memory;

namespace Klacks.Regista.Api.Application.Orchestration;

/// <summary>
/// The memory part of a run's view: the state, the items that were active in the run, the candidates offered under it (at most two
/// proposals per conversation, plus the cards of pasted commands), the items stored directly by the owner's command in it (undo and
/// change), whether a command was refused because the memory is full, and the hints that a stored command may contradict an item that
/// stays active. Incomplete is true when the pass failed after it stored something: the stored items stay, the rest could not be checked. CommandDiscarded is true when the owner's command could not be noted although something else was noted in the same pass.
/// SelectionCapped is true when more project or decision items matched the owner's speech than fit the run. PastedKeywordsSkipped is true when pasted or unclassified text of the newest message named a keyword of an item that was not selected (it names nothing).
/// </summary>
public sealed record RunMemoryView(
    RunMemoryState State, IReadOnlyList<ActiveItemView> ActiveItems, IReadOnlyList<MemoryCandidateView> Offered,
    IReadOnlyList<MemoryItemView> Stored, bool CapReached, IReadOnlyList<MemoryContradictionView> MayContradict,
    bool Incomplete = false, bool CommandDiscarded = false, bool SelectionCapped = false, bool PastedKeywordsSkipped = false);
