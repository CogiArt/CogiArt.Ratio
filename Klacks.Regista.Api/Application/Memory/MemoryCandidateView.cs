// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Regista.Api.Domain.Memory;

namespace Klacks.Regista.Api.Application.Memory;

/// <summary>
/// A candidate as the UI shows it: the English text that would be stored (empty when the owner must write it), the owner's original
/// sentence, origin, state, the item it would replace, and its dates.
/// </summary>
public sealed record MemoryCandidateView(
    Guid Id, MemoryKind Kind, string ProposedText, string OriginQuote, MemoryCandidateOrigin Origin, MemoryCandidateStatus Status,
    Guid? ReplacesItemId, DateTime CreatedUtc, DateTime ExpiresUtc)
{
    /// <param name="candidate">The stored row</param>
    public static MemoryCandidateView Of(MemoryCandidate candidate) =>
        new(candidate.Id, candidate.Kind, candidate.ProposedText, candidate.OriginQuote, candidate.Origin, candidate.Status,
            candidate.ReplacesItemId, candidate.CreatedUtc, candidate.ExpiresUtc);
}
