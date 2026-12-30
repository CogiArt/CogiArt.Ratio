// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Api.Domain.Memory;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Ratio.Api.Infrastructure.Persistence.Memory;

/// <summary>
/// Maps the memory to Ratio's own tables <c>memory_items</c> and <c>memory_candidates</c>: enums as text, the text and quote caps of
/// <see cref="MemoryLimits"/>, an index on owner and status, the keywords as <c>text[]</c> with an empty default. No vector column, no extension (stage 1).
/// </summary>
internal static class MemoryModelConfiguration
{
    /// <param name="modelBuilder">Ratio's model</param>
    internal static void Apply(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<MemoryItem>(entity =>
        {
            entity.ToTable(MemoryTables.Items);
            entity.Property(item => item.Id).ValueGeneratedNever();
            entity.Property(item => item.Kind).HasConversion<string>().HasMaxLength(MemoryLimits.EnumMaxLength);
            entity.Property(item => item.Origin).HasConversion<string>().HasMaxLength(MemoryLimits.EnumMaxLength);
            entity.Property(item => item.Status).HasConversion<string>().HasMaxLength(MemoryLimits.EnumMaxLength);
            entity.Property(item => item.Text).HasMaxLength(MemoryLimits.ItemMaxChars);
            entity.Property(item => item.OriginQuote).HasMaxLength(MemoryLimits.QuoteMaxChars);
            entity.Property(item => item.Keywords).HasColumnType(MemoryTables.KeywordsColumnType).IsRequired().HasDefaultValueSql(MemoryTables.KeywordsDefaultSql);
            entity.Property(item => item.UseCount).HasDefaultValue(0);
            entity.Property(item => item.IsOwnerFact).HasDefaultValue(false);
            entity.Property(item => item.AboutField).HasConversion<string>().HasMaxLength(MemoryLimits.EnumMaxLength);
            entity.HasIndex(item => new { item.OwnerId, item.Status }).HasDatabaseName(MemoryTables.ItemsOwnerStatusIndex);
        });

        modelBuilder.Entity<MemoryCandidate>(entity =>
        {
            entity.ToTable(MemoryTables.Candidates);
            entity.Property(candidate => candidate.Id).ValueGeneratedNever();
            entity.Property(candidate => candidate.Kind).HasConversion<string>().HasMaxLength(MemoryLimits.EnumMaxLength);
            entity.Property(candidate => candidate.Origin).HasConversion<string>().HasMaxLength(MemoryLimits.EnumMaxLength);
            entity.Property(candidate => candidate.Status).HasConversion<string>().HasMaxLength(MemoryLimits.EnumMaxLength);
            entity.Property(candidate => candidate.ProposedText).HasMaxLength(MemoryLimits.ItemMaxChars);
            entity.Property(candidate => candidate.OriginQuote).HasMaxLength(MemoryLimits.QuoteMaxChars);
            entity.Property(candidate => candidate.Keywords).HasColumnType(MemoryTables.KeywordsColumnType).IsRequired().HasDefaultValueSql(MemoryTables.KeywordsDefaultSql);
            entity.Property(candidate => candidate.IsOwnerFact).HasDefaultValue(false);
            entity.Property(candidate => candidate.Heard).HasDefaultValue(false);
            entity.Property(candidate => candidate.AboutField).HasConversion<string>().HasMaxLength(MemoryLimits.EnumMaxLength);
            entity.Property(candidate => candidate.Dose).HasConversion<string>().HasMaxLength(MemoryLimits.EnumMaxLength);
            entity.HasIndex(candidate => new { candidate.OwnerId, candidate.Status }).HasDatabaseName(MemoryTables.CandidatesOwnerStatusIndex);
        });
    }
}
