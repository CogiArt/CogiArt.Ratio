// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net.Http.Json;
using System.Text.Json;
using CogiArt.Ratio.Api.Application.Memory;
using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Api.Infrastructure.Persistence.Vectors;
using CogiArt.Ratio.Tests.Api;
using CogiArt.Ratio.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Ratio.Tests.Memory;

/// <summary>
/// The start of the real application: it starts with and without pgvector, reports which of the two causes applies, creates the
/// vector tables once the extension is enabled, and reports a failed vector migration without stopping.
/// </summary>
[TestFixture]
[NonParallelizable]
public class MemoryVectorStartApiTests
{
    [SetUp]
    public async Task SetUp() => await TestDatabase.ResetAsync();

    [TearDown]
    public async Task TearDown() => await VectorTestDatabase.RemoveAsync();

    [Test]
    public async Task Without_an_enabled_extension_ratio_starts_and_names_the_cause()
    {
        var available = await VectorTestDatabase.IsAvailableAsync();
        await VectorTestDatabase.RemoveAsync();

        using var factory = new RatioApiFactory();
        var status = factory.Services.GetRequiredService<MemoryVectorStatus>();

        status.State.ShouldBe(available ? MemoryVectorState.ExtensionNotEnabled : MemoryVectorState.ExtensionNotInstalled);
        status.ExtensionVersion.ShouldBeNull();
        (await TableExistsAsync()).ShouldBeFalse();
    }

    [Test]
    public async Task After_the_extension_is_enabled_the_next_start_creates_the_table()
    {
        await VectorTestDatabase.RequireAsync();
        await VectorTestDatabase.RemoveAsync();
        using (var before = new RatioApiFactory())
        {
            before.Services.GetRequiredService<MemoryVectorStatus>().State.ShouldBe(MemoryVectorState.ExtensionNotEnabled);
        }

        await VectorTestDatabase.EnableAsync();
        using var after = new RatioApiFactory();
        var status = after.Services.GetRequiredService<MemoryVectorStatus>();

        status.State.ShouldBe(MemoryVectorState.Ready);
        status.ExtensionVersion.ShouldNotBeNullOrEmpty();
        (await TableExistsAsync()).ShouldBeTrue();
    }

    [TestCase("DROP TABLE memory_embeddings")]
    [TestCase("ALTER TABLE memory_embeddings DROP COLUMN embedding")]
    public async Task A_recorded_migration_whose_table_is_gone_is_not_ready(string damage)
    {
        await VectorTestDatabase.RequireAsync();
        await VectorTestDatabase.RemoveAsync();
        await VectorTestDatabase.EnableAsync();
        using (var first = new RatioApiFactory())
        {
            first.Services.GetRequiredService<MemoryVectorStatus>().State.ShouldBe(MemoryVectorState.Ready);
        }

        await using (var context = TestDatabase.CreateContext())
        {
            await context.Database.ExecuteSqlRawAsync(damage);
        }

        using var second = new RatioApiFactory();

        second.Services.GetRequiredService<MemoryVectorStatus>().State.ShouldNotBe(MemoryVectorState.Ready);
    }

    [Test]
    public async Task A_failing_vector_migration_is_reported_and_ratio_still_starts()
    {
        await VectorTestDatabase.RequireAsync();
        await VectorTestDatabase.RemoveAsync();
        await VectorTestDatabase.EnableAsync();
        await using (var context = TestDatabase.CreateContext())
        {
            await context.Database.ExecuteSqlRawAsync("CREATE TABLE memory_embeddings (other int)");
        }

        using var factory = new RatioApiFactory();

        factory.Services.GetRequiredService<MemoryVectorStatus>().State.ShouldBe(MemoryVectorState.MigrationFailed);
    }

    [Test]
    public async Task The_state_route_needs_the_owner()
    {
        using var factory = new RatioApiFactory();

        var response = await factory.CreateGuardedClient().GetAsync("api/memory/vectors");

        response.StatusCode.ShouldBe(System.Net.HttpStatusCode.Unauthorized);
    }

    private static async Task<bool> TableExistsAsync()
    {
        await using var context = TestDatabase.CreateContext();
        return await context.Database
            .SqlQueryRaw<int>("SELECT count(*)::int AS \"Value\" FROM pg_tables WHERE tablename = 'memory_embeddings'")
            .SingleAsync() > 0;
    }
}
