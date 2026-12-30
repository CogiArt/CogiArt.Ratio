// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Domain.Memory;

namespace CogiArt.Ratio.Api.Application.Memory;

/// <summary>
/// A candidate as the UI shows it: the text that would be stored (a fact about the owner in the owner's language, else English;
/// empty when the owner must write it), the owner's original sentence, its keywords, origin, state, the item it would replace
/// (with that item's current text and the owner's sentence it came from, so the owner sees what accepting withdraws), and its dates, and,
/// for the waiting candidates of the memory page only, the conversation it came from, and whether its sentence was only heard.
/// </summary>
public sealed record MemoryCandidateView(
    Guid Id, MemoryKind Kind, string ProposedText, string OriginQuote, IReadOnlyList<string> Keywords, MemoryCandidateOrigin Origin, MemoryCandidateStatus Status,
    Guid? ReplacesItemId, DateTime CreatedUtc, DateTime ExpiresUtc, string? ReplacesText = null, string? ReplacesQuote = null, bool IsFact = false,
    Guid? ConversationId = null, bool Heard = false)
{
    /// <param name="candidate">The stored row</param>
    /// <param name="activeTexts">The texts of the owner's active items by id; the item the candidate names gives the text it replaces, else null</param>
    /// <param name="activeQuotes">The owner's original sentences of those items by id</param>
    public static MemoryCandidateView Of(MemoryCandidate candidate, IReadOnlyDictionary<Guid, string> activeTexts, IReadOnlyDictionary<Guid, string> activeQuotes) =>
        new(candidate.Id, candidate.Kind, candidate.ProposedText, candidate.OriginQuote, candidate.Keywords.ToList(), candidate.Origin, candidate.Status,
            candidate.ReplacesItemId, candidate.CreatedUtc, candidate.ExpiresUtc,
            candidate.ReplacesItemId is { } replaces && activeTexts.TryGetValue(replaces, out var text) ? text : null,
            candidate.ReplacesItemId is { } replaced && activeQuotes.TryGetValue(replaced, out var quote) ? quote : null,
            candidate.IsOwnerFact, Heard: candidate.Heard);
}
