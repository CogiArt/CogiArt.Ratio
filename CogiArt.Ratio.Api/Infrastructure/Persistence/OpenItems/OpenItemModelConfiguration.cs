// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Api.Domain.OpenItems;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Ratio.Api.Infrastructure.Persistence.OpenItems;

/// <summary>Maps the followed lines of "Still open" to one table without any text column; one line per entry of an app.</summary>
internal static class OpenItemModelConfiguration
{
    internal static void Apply(ModelBuilder modelBuilder) =>
        modelBuilder.Entity<OpenItem>(entity =>
        {
            entity.ToTable(OpenItemTables.Items);
            entity.Property(row => row.Id).ValueGeneratedNever();
            entity.HasIndex(row => new { row.OwnerId, row.Source, row.ExternalId }).IsUnique();
        });
}
