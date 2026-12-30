// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Api.Domain.Drafts;
using CogiArt.Ratio.Api.Infrastructure.Persistence.Conversations;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Ratio.Api.Infrastructure.Persistence.Drafts;

/// <summary>Maps the steps on Dictor's drafts. A step goes with its run, so nothing of a deleted or expired conversation stays.</summary>
internal static class DraftStepModelConfiguration
{
    internal static void Apply(ModelBuilder modelBuilder) =>
        modelBuilder.Entity<DraftStep>(entity =>
        {
            entity.ToTable(DraftStepTables.Steps);
            entity.HasKey(step => new { step.RunId, step.OrderId });
            entity.Property(step => step.Kind).HasConversion<string>().HasMaxLength(DraftStepLimits.EnumMaxLength);
            entity.HasIndex(step => new { step.OwnerId, step.OrderId }).HasDatabaseName(DraftStepTables.OwnerOrderIndex);
            entity.HasOne<ConversationRunRow>().WithMany().HasForeignKey(step => step.RunId).OnDelete(DeleteBehavior.Cascade);
        });
}
