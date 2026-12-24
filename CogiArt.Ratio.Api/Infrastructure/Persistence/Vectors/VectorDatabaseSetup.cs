// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Domain.Constants;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Ratio.Api.Infrastructure.Persistence.Vectors;

/// <summary>
/// Sets up the vector context for the database of the main context.
/// </summary>
public static class VectorDatabaseSetup
{
    /// <param name="options">The options builder to configure</param>
    /// <param name="connectionString">The connection string of the main context</param>
    public static DbContextOptionsBuilder Configure(DbContextOptionsBuilder options, string connectionString)
    {
        options.UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable(MemoryVectorTables.MigrationsHistory))
            .UseSnakeCaseNamingConvention();
        return options;
    }
}
