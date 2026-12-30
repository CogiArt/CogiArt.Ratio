// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Drafts;

/// <summary>The steps on Dictor's drafts, without any content.</summary>
public interface IDraftStepStore
{
    /// <summary>Stores what the run saw; an order the run already has a step for is left as it is, unless Dictor had asked back and a draft has come since.</summary>
    Task SaveAsync(int ownerId, Guid conversationId, Guid runId, IReadOnlyList<DraftStepSeen> seen, CancellationToken cancellationToken);

    /// <summary>
    /// Decides whether the owner may be asked about a change of this run, and notes that they are: once per order, not after an answer to a
    /// question of Dictor, within the cards of the conversation, and seldom after several questions that made no rule.
    /// </summary>
    /// <returns>The order the question is about, or null</returns>
    Task<Guid?> TryAskAsync(int ownerId, Guid conversationId, Guid runId, CancellationToken cancellationToken);

    /// <summary>Notes that the question under this run made or changed a rule.</summary>
    Task MadeRuleAsync(int ownerId, Guid runId, CancellationToken cancellationToken);
}
