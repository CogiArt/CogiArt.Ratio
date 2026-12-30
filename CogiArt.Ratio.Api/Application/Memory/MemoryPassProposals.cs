// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Domain.Memory;

namespace CogiArt.Ratio.Api.Application.Memory;

/// <summary>
/// The proposals one pass works with: those it wrote, those a command asked for by card, and every waiting one by its text.
/// </summary>
/// <param name="active">The owner's active items; a text of theirs is never asked for by card</param>
internal sealed class MemoryPassProposals(IReadOnlyList<MemoryItem> active)
{
    private readonly HashSet<string> _activeKeys = active.Select(item => MemoryQuote.DuplicateKey(item.Text)).ToHashSet();
    private readonly Dictionary<string, MemoryCandidate> _waiting = [];

    public List<Guid> Written { get; } = [];

    public List<Guid> Asked { get; } = [];

    public IReadOnlySet<string> ActiveKeys => _activeKeys;

    public MemoryCandidate? Waiting(string key) => _waiting.GetValueOrDefault(key);

    public void Wait(MemoryCandidate candidate) => _waiting.TryAdd(MemoryQuote.DuplicateKey(candidate.ProposedText), candidate);

    public void Wrote(MemoryCandidate candidate)
    {
        Written.Add(candidate.Id);
        Wait(candidate);
    }
}
