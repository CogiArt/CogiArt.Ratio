// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Domain.Drafts;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Ratio.Api.Infrastructure.Persistence.Drafts;

/// <summary>What the memory reads of the steps on Dictor's drafts: one number, nothing else.</summary>
internal static class DraftStepCounts
{
    /// <summary>The questions asked in one conversation; they count like its cards.</summary>
    internal static Task<int> AskedAsync(RatioDbContext db, int ownerId, Guid conversationId, CancellationToken cancellationToken) =>
        db.Set<DraftStep>().CountAsync(
            step => step.OwnerId == ownerId && step.ConversationId == conversationId && step.AskedUtc != null, cancellationToken);
}
