// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.Memory;
using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Domain.Memory;
using CogiArt.Ratio.Api.Infrastructure.Persistence;
using CogiArt.Ratio.Api.Infrastructure.Persistence.Memory;
using CogiArt.Ratio.Api.Infrastructure.Persistence.Vectors;
using CogiArt.Ratio.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;

namespace CogiArt.Ratio.Tests.Memory;

/// <summary>
/// The vector store against <c>ratio_test</c> with pgvector: cosine search of the owner's active items, never across two models,
/// and no vector for a deleted, withdrawn or replaced item.
/// </summary>
[TestFixture]
[NonParallelizable]
public class MemoryVectorStoreTests
{
    private const int Owner = 1;
    private readonly MemoryOwnerLocks _locks = new();
    private readonly FakeEmbeddingModel _model = new();

    [SetUp]
    public async Task SetUp()
    {
        await VectorTestDatabase.RequireAsync();
        await VectorTestDatabase.RemoveAsync();
        await VectorTestDatabase.EnableAsync();
        _model.ModelId = "fake-a";
        await using var vectors = Vectors();
        await vectors.Database.MigrateAsync();
    }

    [TearDown]
    public async Task TearDown() => await VectorTestDatabase.RemoveAsync();

    [Test]
    public async Task The_search_orders_the_owners_items_by_cosine_similarity()
    {
        var invoices = await AddAsync("Invoices go out on Friday.");
        var reports = await AddAsync("Reports are written in French.");
        await FillAsync();

        var hits = await SearchAsync("when do invoices go out", Owner);

        hits.Select(hit => hit.ItemId).ShouldBe([invoices, reports]);
        hits[0].Similarity.ShouldBeGreaterThan(hits[1].Similarity);
        (await SearchAsync("invoices", Owner + 1)).ShouldBeEmpty();
    }

    [Test]
    public async Task Vectors_of_another_model_are_never_compared_and_are_replaced()
    {
        var item = await AddAsync("Invoices go out on Friday.");
        await FillAsync();
        _model.ModelId = "fake-b";

        (await SearchAsync("invoices", Owner)).ShouldBeEmpty();
        await FillAsync();

        (await SearchAsync("invoices", Owner)).Select(hit => hit.ItemId).ShouldBe([item]);
        (await RowsAsync()).ShouldBe(1);
    }

    [Test]
    public async Task Withdrawing_replacing_and_deleting_take_the_vector_along()
    {
        var withdrawn = await AddAsync("Invoices go out on Friday.");
        var replaced = await AddAsync("Reports are written in French.");
        await FillAsync();

        await using (var db = TestDatabase.CreateContext())
        {
            (await Store(db).WithdrawItemAsync(Owner, withdrawn, CancellationToken.None)).ShouldBe(MemoryOutcome.Done);
        }

        (await RowsAsync()).ShouldBe(1);
        await AddAsync("Reports are written in Italian.", replaced);
        (await RowsAsync()).ShouldBe(0);

        var deleted = await AddAsync("Keep it short.");
        await FillAsync();
        await using (var db = TestDatabase.CreateContext())
        {
            await db.Set<MemoryItem>().Where(item => item.Id == deleted).ExecuteDeleteAsync();
        }

        (await SearchAsync("short", Owner)).Select(hit => hit.ItemId).ShouldNotContain(deleted);
        (await RowsAsync()).ShouldBe(1);
    }

    [Test]
    public async Task A_vector_computed_for_an_item_that_no_longer_applies_is_not_stored()
    {
        var item = await AddAsync("Invoices go out on Friday.");
        await using (var db = TestDatabase.CreateContext())
        {
            await Store(db).WithdrawItemAsync(Owner, item, CancellationToken.None);
        }

        await using var vectors = Vectors();
        await new MemoryVectorStore(vectors, TimeProvider.System)
            .SaveAsync(Source(item, "Invoices go out on Friday."), "fake-a", "hash", FakeEmbeddingModel.Vector("late"), CancellationToken.None);

        (await RowsAsync()).ShouldBe(0);
    }

    [Test]
    public async Task A_changed_text_has_no_vector_until_it_is_computed_again()
    {
        var item = await AddAsync("Invoices go out on Friday.");
        await FillAsync();

        await using (var db = TestDatabase.CreateContext())
        {
            (await Store(db).ChangeItemAsync(Owner, item, "Invoices go out on Monday.", MessageSegmentKind.Speech, null, null, CancellationToken.None))
                .ShouldBe(MemoryOutcome.Done);
        }

        (await RowsAsync()).ShouldBe(0);
        await using (var vectors = Vectors())
        {
            await new MemoryVectorStore(vectors, TimeProvider.System)
                .SaveAsync(Source(item, "Invoices go out on Friday."), "fake-a", "hash", FakeEmbeddingModel.Vector("late"), CancellationToken.None);
        }

        (await RowsAsync()).ShouldBe(0);
        await FillAsync();
        (await RowsAsync()).ShouldBe(1);
    }

    [Test]
    public async Task Without_the_vector_table_an_item_can_still_be_changed_withdrawn_and_deleted()
    {
        var item = await AddAsync("Invoices go out on Friday.");
        await using var db = TestDatabase.CreateContext();
        await db.Database.ExecuteSqlRawAsync("DROP TABLE memory_embeddings");

        (await Store(db).ChangeItemAsync(Owner, item, "Invoices go out on Monday.", MessageSegmentKind.Speech, null, null, CancellationToken.None))
            .ShouldBe(MemoryOutcome.Done);
        (await Store(db).WithdrawItemAsync(Owner, item, CancellationToken.None)).ShouldBe(MemoryOutcome.Done);
        (await Store(db).DeleteItemAsync(Owner, item, CancellationToken.None)).ShouldBe(MemoryOutcome.Done);
    }

    private static MemoryEmbeddingSource Source(Guid item, string text) => new(item, text, text, null, null);

    private static VectorDbContext Vectors()
    {
        var options = new DbContextOptionsBuilder<VectorDbContext>();
        VectorDatabaseSetup.Configure(options, TestDatabase.ConnectionString);
        return new VectorDbContext(options.Options);
    }

    private static MemoryStore Store(RatioDbContext db, MemoryOwnerLocks locks) => new(db, TimeProvider.System, locks);

    private MemoryStore Store(RatioDbContext db) => Store(db, _locks);

    private async Task<Guid> AddAsync(string text, Guid? replaces = null)
    {
        await using var db = TestDatabase.CreateContext();
        var result = await Store(db).ActivateItemAsync(
            new MemoryActivation(Owner, MemoryKind.Preference, text, text, MemoryItemOrigin.OwnerCommand, null, null, replaces, []),
            CancellationToken.None);
        result.Outcome.ShouldBe(MemoryOutcome.Done);
        return result.Item!.Id;
    }

    private async Task FillAsync()
    {
        await using var vectors = Vectors();
        await new MemoryEmbeddingPass(new MemoryVectorStore(vectors, TimeProvider.System), _model, new MemoryEmbeddingFailures(), NullLogger<MemoryEmbeddingPass>.Instance)
            .RunAsync(CancellationToken.None);
    }

    private async Task<IReadOnlyList<MemoryVectorHit>> SearchAsync(string query, int owner)
    {
        await using var vectors = Vectors();
        return await new MemoryVectorStore(vectors, TimeProvider.System)
            .SearchAsync(owner, _model.ModelId, FakeEmbeddingModel.Vector(query), 10, CancellationToken.None);
    }

    private static async Task<int> RowsAsync()
    {
        await using var db = TestDatabase.CreateContext();
        return await db.Database.SqlQueryRaw<int>("SELECT count(*)::int AS \"Value\" FROM memory_embeddings").SingleAsync();
    }
}
