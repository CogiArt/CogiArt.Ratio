// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Domain.Reading;

namespace CogiArt.Ratio.Api.Application.Reading;

/// <summary>
/// The shown guesses of an owner (scoped), each with its message read live from the conversation. A guess whose conversation is not
/// readable (expired, deleted) is left out, so no list and no count names it. It writes nothing.
/// </summary>
/// <param name="store">The guesses</param>
/// <param name="runs">The runs in memory</param>
public sealed class GuessReader(IReadingStore store, OrchestrationRunStore runs)
{
    private const string SegmentSeparator = "\n\n";

    /// <summary>
    /// The stored guesses that still count: every declined one, and a waiting one while the run of its evidence is readable.
    /// </summary>
    public async Task<IReadOnlyList<MemoryGuess>> StoredAsync(int ownerId, CancellationToken cancellationToken)
    {
        var all = await store.GuessesAsync(ownerId, cancellationToken);
        var evidence = await store.EvidenceAsync(ownerId, cancellationToken);
        var readable = runs.AllConversations(ownerId).SelectMany(conversation => conversation).Select(run => run.Id).ToHashSet();
        return Live(all, evidence, readable);
    }

    /// <summary>Of the guesses read before, those that still count with these readable runs; it asks nothing.</summary>
    public static IReadOnlyList<MemoryGuess> Live(
        IReadOnlyList<MemoryGuess> all, IReadOnlyList<MemoryGuessEvidence> evidence, IReadOnlySet<Guid> readableRunIds)
    {
        var live = evidence.Where(entry => readableRunIds.Contains(entry.RunId)).Select(entry => entry.GuessId).ToHashSet();
        return all.Where(guess => guess.State == GuessState.Declined || live.Contains(guess.Id)).ToList();
    }

    public async Task<IReadOnlyList<GuessView>> ShownAsync(int ownerId, CancellationToken cancellationToken)
    {
        var shown = await store.ShownAsync(ownerId, cancellationToken);
        if (shown.Count == 0)
        {
            return [];
        }

        var readable = runs.AllConversations(ownerId).SelectMany(conversation => conversation).ToDictionary(run => run.Id);
        return shown
            .Where(entry => readable.ContainsKey(entry.Evidence.RunId))
            .Select(entry =>
            {
                var run = readable[entry.Evidence.RunId];
                return new GuessView(
                    entry.Guess.Id, entry.Guess.Matter, entry.Guess.Turn, entry.Guess.FoundUtc, entry.Guess.ShownUtc!.Value,
                    string.Join(SegmentSeparator, run.OwnerSegments.Select(segment => segment.Text)), run.StartedUtc,
                    entry.Evidence.ConversationId, entry.Evidence.RunId);
            })
            .ToList();
    }
}
