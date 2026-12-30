// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.Memory;
using CogiArt.Ratio.Api.Domain.Memory;

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// Brings the memory part of a run's view up to date: the run keeps only the ids of what its pass offered, stored and read; on every
/// read the offered cards stay only while they still wait, the stored and read items only while they are still active (a stored item
/// shows its current text), an offered card names the entry it replaces only while that entry is active
/// (it shows it as it reads now), and a contradiction hint only while both its items are active (it shows the old one as it reads now), and the number of the line or collecting card is counted anew. Cap, incomplete, command-discarded and check-failed flags stay as the pass left them. When the store cannot be read, <see cref="Unavailable"/> keeps those flags and drops what cannot be checked.
/// </summary>
public static class RunMemoryCurrent
{
    /// <param name="memory">The memory part as the run holds it</param>
    /// <returns>The ids of the candidates and of the items the part names</returns>
    public static (IReadOnlyList<Guid> CandidateIds, IReadOnlyList<Guid> ItemIds) Names(RunMemoryView memory) =>
        (memory.Offered.Select(card => card.Id).ToList(),
            memory.ActiveItems.Select(item => item.Id)
                .Concat(memory.Offered.Select(card => card.ReplacesItemId).OfType<Guid>())
                .Concat(memory.Stored.Select(item => item.Id))
                .Concat(memory.MayContradict.SelectMany(hint => new[] { hint.StoredItemId, hint.OldItemId }))
                .Distinct().ToList());

    /// <param name="memory">The memory part as the run holds it</param>
    /// <param name="current">What the store holds now about the ids it names</param>
    public static RunMemoryView Apply(RunMemoryView memory, MemoryCurrent current)
    {
        var waiting = current.WaitingCandidateIds.ToHashSet();
        var active = current.ActiveItems.ToDictionary(item => item.Id);
        return memory with
        {
            ActiveItems = memory.ActiveItems.Where(item => active.ContainsKey(item.Id)).ToList(),
            Offered = memory.Offered.Where(card => waiting.Contains(card.Id)).Select(card => WithEntry(card, active)).ToList(),
            Stored = memory.Stored.Where(item => active.ContainsKey(item.Id)).Select(item => MemoryItemView.Of(active[item.Id])).ToList(),
            MayContradict = memory.MayContradict
                .Where(hint => active.ContainsKey(hint.StoredItemId) && active.ContainsKey(hint.OldItemId))
                .Select(hint => hint with { OldText = active[hint.OldItemId].Text, OldQuote = active[hint.OldItemId].OriginQuote }).ToList(),
            DoseCount = memory.Dose switch
            {
                MemoryDose.Normal => current.UnshownProposals,
                MemoryDose.Many => current.WaitingInConversation,
                _ => 0,
            },
        };
    }

    // Without the entry the card asks nothing and keeps both by itself; an edited entry is still asked about, as it reads now.
    private static MemoryCandidateView WithEntry(MemoryCandidateView card, Dictionary<Guid, MemoryItem> active) =>
        card.ReplacesItemId is { } id
            ? card with { ReplacesText = active.GetValueOrDefault(id)?.Text, ReplacesQuote = active.GetValueOrDefault(id)?.OriginQuote }
            : card;

    /// <summary>The part when the store could not be read: state Unavailable, the flags of the pass kept, every card, item and hint dropped (none can be verified) and the number of the line or collecting card set to 0; Dose stays, so an older run's line does not come back.</summary>
    /// <param name="memory">The memory part as the run holds it</param>
    public static RunMemoryView Unavailable(RunMemoryView memory) =>
        memory with { State = RunMemoryState.Unavailable, ActiveItems = [], Offered = [], Stored = [], MayContradict = [], DoseCount = 0, Correction = null };
}
