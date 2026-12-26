// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.EntityFrameworkCore;

namespace CogiArt.Ratio.Api.Infrastructure.Persistence.Conversations;

/// <summary>Maps the stored conversations to the table <c>conversation_runs</c>.</summary>
internal static class ConversationModelConfiguration
{
    public const string Table = "conversation_runs";

    internal static void Apply(ModelBuilder modelBuilder) =>
        modelBuilder.Entity<ConversationRunRow>(entity =>
        {
            entity.ToTable(Table);
            entity.Property(row => row.Id).ValueGeneratedNever();
            entity.Property(row => row.Data).HasColumnType("jsonb");
            entity.HasIndex(row => new { row.OwnerId, row.ConversationId });
        });
}
