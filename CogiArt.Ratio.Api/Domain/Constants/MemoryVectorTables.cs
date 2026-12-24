// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Domain.Constants;

/// <summary>
/// Names of the vector part of Ratio's database: the table of the memory vectors, the history table of the vector context's
/// migrations and the PostgreSQL extension pgvector, which only the installation switches on.
/// </summary>
public static class MemoryVectorTables
{
    public const string Embeddings = "memory_embeddings";
    public const string MigrationsHistory = "__ef_vector_migrations_history";
    public const string Extension = "vector";
}
