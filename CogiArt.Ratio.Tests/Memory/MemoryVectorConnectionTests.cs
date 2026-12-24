// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Infrastructure.Persistence.Vectors;
using CogiArt.Ratio.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace CogiArt.Ratio.Tests.Memory;

/// <summary>
/// The vector store gives its database connection back after every read and write, so a long run holds none. It runs without
/// pgvector: a table of the same name without the vector column serves the statements that read no vector.
/// </summary>
[TestFixture]
[NonParallelizable]
public class MemoryVectorConnectionTests
{
    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        await using var context = TestDatabase.CreateContext();
        await context.Database.ExecuteSqlRawAsync(
            "DROP TABLE IF EXISTS memory_embeddings; CREATE TABLE memory_embeddings (item_id uuid, model_id text, text_hash text)");
    }

    [TearDown]
    public async Task TearDown() => await VectorTestDatabase.RemoveAsync();

    [Test]
    public async Task After_a_read_the_connection_is_closed()
    {
        await using var vectors = Vectors();

        await new MemoryVectorStore(vectors, TimeProvider.System).SourcesAsync(CancellationToken.None);

        vectors.Database.GetDbConnection().State.ShouldBe(System.Data.ConnectionState.Closed);
    }

    [Test]
    public async Task After_a_failed_statement_the_connection_is_closed()
    {
        await using var vectors = Vectors();
        var store = new MemoryVectorStore(vectors, TimeProvider.System);

        await Should.ThrowAsync<Npgsql.PostgresException>(
            () => store.SearchAsync(1, "model", [1f], 1, CancellationToken.None));

        vectors.Database.GetDbConnection().State.ShouldBe(System.Data.ConnectionState.Closed);
    }

    private static VectorDbContext Vectors()
    {
        var options = new DbContextOptionsBuilder<VectorDbContext>();
        VectorDatabaseSetup.Configure(options, TestDatabase.ConnectionString);
        return new VectorDbContext(options.Options);
    }
}
