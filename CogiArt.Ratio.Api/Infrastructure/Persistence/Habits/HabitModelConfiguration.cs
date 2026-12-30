// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Api.Domain.Habits;
using CogiArt.Ratio.Api.Infrastructure.Persistence.Conversations;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Ratio.Api.Infrastructure.Persistence.Habits;

/// <summary>
/// Maps the tables of the supposed habits. The evidence references its habit and its run, both with cascade, so it goes in the same
/// statement as either; the trigger of the migration then drops a waiting habit left with too little of it.
/// </summary>
internal static class HabitModelConfiguration
{
    internal static void Apply(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<MemoryHabit>(entity =>
        {
            entity.ToTable(HabitTables.Habits, table =>
            {
                table.HasCheckConstraint(
                    HabitTables.DeclinedIsBareCheck,
                    "state <> 'Declined' OR (shown_sentence IS NULL AND kind IS NULL AND cardinality(keywords) = 0 AND declined_utc IS NOT NULL)");
                table.HasCheckConstraint(
                    HabitTables.ShownHasSentenceCheck, "state <> 'Waiting' OR (shown_utc IS NULL) = (shown_sentence IS NULL)");
            });
            entity.Property(habit => habit.Id).ValueGeneratedNever();
            entity.Property(habit => habit.Sentence).HasMaxLength(HabitLimits.SentenceMaxChars);
            entity.Property(habit => habit.ShownSentence).HasMaxLength(HabitLimits.SentenceMaxChars);
            entity.Property(habit => habit.Kind).HasConversion<string>().HasMaxLength(MemoryLimits.EnumMaxLength);
            entity.Property(habit => habit.State).HasConversion<string>().HasMaxLength(MemoryLimits.EnumMaxLength);
            entity.HasIndex(habit => new { habit.OwnerId, habit.State }).HasDatabaseName(HabitTables.HabitsOwnerIndex);
        });

        modelBuilder.Entity<MemoryHabitEvidence>(entity =>
        {
            entity.ToTable(HabitTables.Evidence);
            entity.HasKey(evidence => new { evidence.HabitId, evidence.RunId });
            entity.HasOne<MemoryHabit>().WithMany().HasForeignKey(evidence => evidence.HabitId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<ConversationRunRow>().WithMany().HasForeignKey(evidence => evidence.RunId).OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(evidence => evidence.RunId).HasDatabaseName(HabitTables.EvidenceRunIndex);
        });

        modelBuilder.Entity<MemoryHabitSwitch>(entity =>
        {
            entity.ToTable(HabitTables.Switches);
            entity.HasKey(row => row.OwnerId);
            entity.Property(row => row.OwnerId).ValueGeneratedNever();
        });
    }
}
