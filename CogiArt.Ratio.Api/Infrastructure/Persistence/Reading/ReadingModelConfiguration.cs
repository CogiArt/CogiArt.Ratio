// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Api.Domain.Reading;
using CogiArt.Ratio.Api.Infrastructure.Persistence.Conversations;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Ratio.Api.Infrastructure.Persistence.Reading;

/// <summary>
/// Maps the tables of the weekly reading. The evidence references its guess and its run, both with cascade, so it goes in the same
/// statement as either, however the run is deleted; the trigger of the migration then drops a waiting guess left without evidence.
/// </summary>
internal static class ReadingModelConfiguration
{
    internal static void Apply(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<MemoryGuess>(entity =>
        {
            entity.ToTable(ReadingTables.Guesses);
            entity.Property(guess => guess.Id).ValueGeneratedNever();
            entity.Property(guess => guess.Kind).HasConversion<string>().HasMaxLength(MemoryLimits.EnumMaxLength);
            entity.Property(guess => guess.Turn).HasConversion<string>().HasMaxLength(ReadingLimits.TurnMaxLength);
            entity.Property(guess => guess.State).HasConversion<string>().HasMaxLength(MemoryLimits.EnumMaxLength);
            entity.Property(guess => guess.Matter).HasMaxLength(ReadingLimits.MatterMaxChars);
            entity.HasIndex(guess => new { guess.OwnerId, guess.State }).HasDatabaseName(ReadingTables.GuessesOwnerStateIndex);
        });

        modelBuilder.Entity<MemoryGuessEvidence>(entity =>
        {
            entity.ToTable(ReadingTables.Evidence);
            entity.HasKey(evidence => new { evidence.GuessId, evidence.RunId });
            entity.HasOne<MemoryGuess>().WithMany().HasForeignKey(evidence => evidence.GuessId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<ConversationRunRow>().WithMany().HasForeignKey(evidence => evidence.RunId).OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(evidence => evidence.RunId).HasDatabaseName(ReadingTables.EvidenceRunIndex);
        });

        modelBuilder.Entity<MemoryReading>(entity =>
        {
            entity.ToTable(ReadingTables.Readings);
            entity.Property(reading => reading.Id).ValueGeneratedNever();
            entity.Property(reading => reading.Outcome).HasConversion<string>().HasMaxLength(MemoryLimits.EnumMaxLength);
            entity.HasIndex(reading => new { reading.OwnerId, reading.StartedUtc }).HasDatabaseName(ReadingTables.ReadingsOwnerStartedIndex);
        });

        modelBuilder.Entity<MemoryLongTurnSwitch>(entity =>
        {
            entity.ToTable(ReadingTables.LongTurnSwitches);
            entity.HasKey(row => row.OwnerId);
            entity.Property(row => row.OwnerId).ValueGeneratedNever();
        });
    }
}
