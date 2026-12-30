// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.AboutMe;
using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Domain.Memory;

namespace CogiArt.Ratio.Api.Application.Memory;

/// <summary>
/// What a pass came to: Done or NotNoted, the candidates offered under the run (pasted-command cards first, then at most two
/// proposals of the conversation and the facts about the owner), the dose of the conversation when it needs a line or a collecting card, the items the owner's command stored, whether a command was refused because the memory is full, and the hints that a
/// stored command may contradict an item that stays active. Incomplete is true when the pass failed after it had already stored an
/// item or written a waiting card or proposal: what is listed stays, the rest of the conversation was not checked. CommandDiscarded is true when a command entry was discarded as unusable, whether or not something else was noted in the same pass (state Done or NotNoted).
/// LeftToAboutMe holds the owner's sentences that say a field of «About me» and got no card, because the house takes them there.
/// Found is true when the model named anything lasting in the newest message, whatever became of it.
/// CheckFailed is true when the model call of the pass failed, timed out or gave an invalid answer, so nothing of the newest message was noted; a partial pass says Incomplete instead.
/// </summary>
public sealed record MemoryPassResult(
    RunMemoryState State, IReadOnlyList<MemoryCandidateView> Offered, IReadOnlyList<MemoryItemView> Stored, bool CapReached,
    IReadOnlyList<MemoryContradictionView> MayContradict,
    bool Incomplete = false,
    bool CommandDiscarded = false,
    MemoryDose? Dose = null,
    IReadOnlyList<OwnerFactQuote>? LeftToAboutMe = null,
    bool Found = false,
    bool CheckFailed = false);
