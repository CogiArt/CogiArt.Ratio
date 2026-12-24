// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.EntityFrameworkCore;

namespace CogiArt.Ratio.Tests.Integration;

/// <summary>
/// What only an administrator may do, done by the test setup in <c>ratio_test</c>: switch pgvector on and off. A test that needs
/// pgvector is skipped with a message where the PostgreSQL server does not have it.
/// </summary>
internal static class VectorTestDatabase
{
    internal const string Missing = "pgvector is not installed on this PostgreSQL server; this test runs where it is (CI, Linux job).";

    private const string AvailableQuery =
        "SELECT count(*)::int AS \"Value\" FROM pg_available_extensions WHERE name = 'vector'";

    internal static async Task<bool> IsAvailableAsync()
    {
        await TestDatabase.ResetAsync();
        await using var context = TestDatabase.CreateContext();
        return await context.Database.SqlQueryRaw<int>(AvailableQuery).SingleAsync() > 0;
    }

    internal static async Task RequireAsync()
    {
        if (!await IsAvailableAsync())
        {
            Assert.Ignore(Missing);
        }
    }

    internal static async Task EnableAsync()
    {
        await using var context = TestDatabase.CreateContext();
        await context.Database.ExecuteSqlRawAsync("CREATE EXTENSION IF NOT EXISTS vector");
    }

    internal static async Task RemoveAsync()
    {
        await using var context = TestDatabase.CreateContext();
        await context.Database.ExecuteSqlRawAsync(
            "DROP TABLE IF EXISTS memory_embeddings; DROP TABLE IF EXISTS __ef_vector_migrations_history; "
            + "DROP FUNCTION IF EXISTS memory_embeddings_drop_stale() CASCADE; DROP EXTENSION IF EXISTS vector");
    }
}
