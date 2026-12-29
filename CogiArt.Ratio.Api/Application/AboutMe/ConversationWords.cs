// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.Memory;
using CogiArt.Ratio.Api.Application.Orchestration;

namespace CogiArt.Ratio.Api.Application.AboutMe;

/// <summary>What a conversation holds for «About me»: its messages, and the owner's sentences the memory pass assigned to a field.</summary>
public static class ConversationWords
{
    /// <param name="runs">The runs of the conversation, oldest first</param>
    public static IReadOnlyList<RunMessageView> Messages(IReadOnlyList<OrchestrationRunState> runs) => runs.SelectMany(run => run.View().Messages).ToList();

    /// <summary>The sentences the memory pass left to «About me» instead of asking.</summary>
    /// <param name="runs">The runs of the conversation</param>
    public static IReadOnlyList<OwnerFactQuote> LeftToAboutMe(IReadOnlyList<OrchestrationRunState> runs) => runs.SelectMany(run => run.LeftToAboutMe()).ToList();

    /// <summary>Every sentence with a field: waiting, kept, or left to «About me».</summary>
    /// <param name="runs">The runs of the conversation</param>
    /// <param name="memory">The memory store</param>
    /// <param name="ownerId">The owner</param>
    /// <param name="conversationId">The conversation</param>
    /// <param name="cancellationToken">The caller's end</param>
    public static async Task<IReadOnlyList<OwnerFactQuote>> FactsAsync(
        IReadOnlyList<OrchestrationRunState> runs, IMemoryStore memory, int ownerId, Guid conversationId, CancellationToken cancellationToken)
    {
        var waiting = await memory.WaitingCandidatesAsync(ownerId, cancellationToken);
        var active = await memory.ActiveItemsAsync(ownerId, cancellationToken);
        var own = await memory.ConversationCandidateIdsAsync(ownerId, conversationId, cancellationToken);
        return waiting.Where(candidate => candidate.ConversationId == conversationId && candidate.AboutField is not null)
            .Select(candidate => new OwnerFactQuote(candidate.AboutField!.Value, candidate.OriginQuote))
            .Concat(active.Where(item => item.IsOwnerFact && item.AboutField is not null && item.CandidateId is { } id && own.Contains(id))
                .Select(item => new OwnerFactQuote(item.AboutField!.Value, item.OriginQuote)))
            .Concat(LeftToAboutMe(runs))
            .ToList();
    }
}
