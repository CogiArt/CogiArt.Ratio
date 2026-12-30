// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.Drafts;
using CogiArt.Ratio.Api.Application.Memory;
using CogiArt.Ratio.Api.Domain.Memory;

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// The memory part of a run's view: the state, the items that were active in the run, the candidates offered under it (at most two
/// proposals per conversation, plus the cards of pasted commands), the items stored directly by the owner's command in it (undo and
/// change), whether a command was refused because the memory is full, and the hints that a stored command may contradict an item that
/// stays active. Incomplete is true when the pass failed after it stored something: the stored items stay, the rest could not be checked. CommandDiscarded is true when the owner's command could not be noted although something else was noted in the same pass.
/// SelectionCapped is true when more project or decision items matched the owner's speech than fit the run. PastedKeywordsSkipped is true when pasted or unclassified text of the newest message named a keyword of an item that was not selected (it names nothing).
/// Dose is Normal (a line) or Many (one collecting card) when the conversation has too many proposals for cards; DoseCount is its live number
/// (the line: waiting proposals not shown as cards; the collecting card: all waiting candidates of the conversation), 0 when there is nothing to show.
/// SearchSentenceUsed is true when the model made a search sentence from the owner's last messages and the memory was searched with it; the sentence itself is nowhere.
/// CheckFailed is true when the pass of this answered run failed and noted nothing; whether the message held a command is not known then.
/// Correction asks whether a change of a draft holds from now on; only the newest run of a conversation shows it.
/// </summary>
public sealed record RunMemoryView(
    RunMemoryState State, IReadOnlyList<ActiveItemView> ActiveItems, IReadOnlyList<MemoryCandidateView> Offered,
    IReadOnlyList<MemoryItemView> Stored, bool CapReached, IReadOnlyList<MemoryContradictionView> MayContradict,
    bool Incomplete = false, bool CommandDiscarded = false, bool SelectionCapped = false, bool PastedKeywordsSkipped = false,
    MemoryDose? Dose = null, int DoseCount = 0, bool SearchSentenceUsed = false, CorrectionQuestion? Correction = null, bool CheckFailed = false);
