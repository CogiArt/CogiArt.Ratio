// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Data.Common;
using CogiArt.Ratio.Api.Application.Memory;
using CogiArt.Ratio.Api.Domain.Constants;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Ratio.Api.Infrastructure.Persistence.Vectors;

/// <summary>
/// The start check of the vector tables, after the main migration: with pgvector enabled the vector context is migrated, else the
/// cause and the setup step are logged and Ratio goes on with keywords. It never stops the start and never touches the extension.
/// </summary>
/// <param name="db">The vector context</param>
/// <param name="status">Receives the result</param>
/// <param name="model">Whether a model can compute vectors; without one the log says that keywords are used</param>
/// <param name="logger">Causes and exception types only</param>
public sealed class VectorDatabaseStart(
    VectorDbContext db, MemoryVectorStatus status, IEmbeddingModel model, ILogger<VectorDatabaseStart> logger)
{
    private const string EnabledVersionQuery = "SELECT extversion AS \"Value\" FROM pg_extension WHERE extname = {0}";
    private const string AvailableQuery = "SELECT name AS \"Value\" FROM pg_available_extensions WHERE name = {0}";

    private const string TableQuery =
        "SELECT EXISTS (SELECT 1 FROM pg_attribute WHERE attrelid = to_regclass({0}) AND attname = 'embedding' AND NOT attisdropped) AS \"Value\"";

    public async Task RunAsync()
    {
        string? version = null;
        try
        {
            version = (await db.Database.SqlQueryRaw<string>(EnabledVersionQuery, MemoryVectorTables.Extension).ToListAsync())
                .SingleOrDefault();
            if (version is null)
            {
                var installed = (await db.Database.SqlQueryRaw<string>(AvailableQuery, MemoryVectorTables.Extension).ToListAsync()).Count > 0;
                Report(installed);
                return;
            }

            await db.Database.MigrateAsync();
            if (!await db.Database.SqlQueryRaw<bool>(TableQuery, MemoryVectorTables.Embeddings).SingleAsync())
            {
                status.Set(MemoryVectorState.TableMissing, version);
                logger.LogWarning(
                    "The vector migration is recorded but the table or its vector column is gone; memories are found by keywords only. Drop what is left of memory_embeddings and the table __ef_vector_migrations_history, then restart Ratio.");
                return;
            }

            status.Set(MemoryVectorState.Ready, version);
            if (!model.IsAvailable)
            {
                logger.LogWarning("The vector tables are ready, but there is no embedding model; memories are found by keywords only.");
            }
        }
        catch (Exception exception) when (exception is DbException or InvalidOperationException)
        {
            status.Set(MemoryVectorState.MigrationFailed, version);
            logger.LogWarning("The vector tables could not be set up ({ExceptionType}); memories are found by keywords only.", exception.GetType().Name);
        }
    }

    private void Report(bool installed)
    {
        if (installed)
        {
            status.Set(MemoryVectorState.ExtensionNotEnabled, null);
            logger.LogWarning(
                "pgvector is installed but not enabled for Ratio's database; memories are found by keywords only. A database administrator enables the extension 'vector' in that database, then Ratio is restarted.");
            return;
        }

        status.Set(MemoryVectorState.ExtensionNotInstalled, null);
        logger.LogWarning(
            "pgvector is not installed on this PostgreSQL server; memories are found by keywords only. Install the pgvector package of this PostgreSQL version, enable the extension 'vector' in Ratio's database as administrator, then restart Ratio.");
    }
}
