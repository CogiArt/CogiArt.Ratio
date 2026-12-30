// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Api.Domain.Promises;
using CogiArt.Ratio.Api.Infrastructure.Persistence.Conversations;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Ratio.Api.Infrastructure.Persistence.Promises;

/// <summary>
/// Maps the three tables of the promises. A line and a reading mark reference their run with cascade, so both go in the same statement
/// as it; a kept line has no run any more and stays.
/// </summary>
internal static class PromiseModelConfiguration
{
    internal static void Apply(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Promise>(entity =>
        {
            entity.ToTable(PromiseTables.Promises, table =>
            {
                table.HasCheckConstraint(PromiseTables.OpenHasMatterCheck, "\"end\" IS NOT NULL OR matter IS NOT NULL");
                table.HasCheckConstraint(PromiseTables.OpenIsHeldCheck, "\"end\" IS NOT NULL OR run_id IS NOT NULL OR kept_utc IS NOT NULL");
                table.HasCheckConstraint(
                    PromiseTables.BareWithoutMatterCheck, "matter IS NOT NULL OR (run_id IS NULL AND due_on IS NULL AND quote_start IS NULL)");
                table.HasCheckConstraint(
                    PromiseTables.QuotePlaceCheck,
                    "(quote_start IS NULL) = (quote_length IS NULL) AND (run_id IS NOT NULL OR quote_start IS NULL)");
                table.HasCheckConstraint(PromiseTables.EndedCheck, "(\"end\" IS NULL) = (ended_utc IS NULL)");
                table.HasCheckConstraint(PromiseTables.NoPromiseCheck, "\"end\" IS DISTINCT FROM 'NoPromise' OR matter IS NULL");
            });
            entity.Property(line => line.Id).ValueGeneratedNever();
            entity.Property(line => line.Matter).HasMaxLength(PromiseLimits.MatterMaxChars);
            entity.Property(line => line.End).HasConversion<string>().HasMaxLength(PromiseLimits.EndMaxLength);
            entity.Property(line => line.OfferAnswer).HasConversion<string>().HasMaxLength(PromiseLimits.OfferAnswerMaxLength);
            entity.HasOne<ConversationRunRow>().WithMany().HasForeignKey(line => line.RunId).OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(line => new { line.OwnerId, line.End }).HasDatabaseName(PromiseTables.PromisesOwnerIndex);
            entity.HasIndex(line => line.RunId).HasDatabaseName(PromiseTables.PromisesRunIndex);
        });

        modelBuilder.Entity<PromiseMessage>(entity =>
        {
            entity.ToTable(PromiseTables.Messages);
            entity.HasKey(mark => mark.RunId);
            entity.Property(mark => mark.RunId).ValueGeneratedNever();
            entity.HasOne<ConversationRunRow>().WithOne().HasForeignKey<PromiseMessage>(mark => mark.RunId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<PromiseSwitch>(entity =>
        {
            entity.ToTable(PromiseTables.Switches);
            entity.HasKey(row => row.OwnerId);
            entity.Property(row => row.OwnerId).ValueGeneratedNever();
            entity.Property(row => row.HelpedByOffer).HasDefaultValue(0);
            entity.Property(row => row.HelpedByButton).HasDefaultValue(0);
        });
    }
}
