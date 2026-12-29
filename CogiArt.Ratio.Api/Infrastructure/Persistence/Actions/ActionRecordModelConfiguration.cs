// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.Actions;
using CogiArt.Ratio.Api.Domain.Constants;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Ratio.Api.Infrastructure.Persistence.Actions;

/// <summary>
/// Maps the record of actions to three narrow tables with no foreign key to the conversations: it outlives them. The only strings are
/// capped ones, so the columns cannot hold content.
/// </summary>
internal static class ActionRecordModelConfiguration
{
    internal static void Apply(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<ActionRun>(entity =>
        {
            entity.ToTable(ActionRecordTables.Runs);
            entity.HasKey(row => row.RunId);
            entity.Property(row => row.RunId).ValueGeneratedNever();
            entity.HasIndex(row => new { row.OwnerId, row.ConversationId });
            entity.HasIndex(row => row.StartedUtc);
        });
        modelBuilder.Entity<ActionCall>(entity =>
        {
            entity.ToTable(ActionRecordTables.Calls);
            entity.Property(row => row.Id).ValueGeneratedNever();
            entity.Property(row => row.Tool).HasMaxLength(ActionRecordLimits.ToolNameMaxChars);
            entity.Property(row => row.LibraryOutcome).HasMaxLength(ActionRecordLimits.LibraryOutcomeMaxChars);
            entity.HasIndex(row => new { row.RunId, row.Ordinal }).IsUnique();
            entity.HasIndex(row => row.OwnerId);
            entity.HasOne<ActionRun>().WithMany().HasForeignKey(row => row.RunId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<ActionCallArgument>(entity =>
        {
            entity.ToTable(ActionRecordTables.Arguments);
            entity.HasKey(row => new { row.CallId, row.Position });
            entity.Property(row => row.Name).HasMaxLength(ActionRecordLimits.ArgumentNameMaxChars);
            entity.HasOne<ActionCall>().WithMany().HasForeignKey(row => row.CallId).OnDelete(DeleteBehavior.Cascade);
        });
    }
}
