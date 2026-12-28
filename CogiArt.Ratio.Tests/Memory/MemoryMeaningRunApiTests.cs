// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using CogiArt.Ratio.Api.Application.Memory;
using CogiArt.Ratio.Api.Domain.Memory;
using CogiArt.Ratio.Tests.Integration;
using CogiArt.Ratio.Tests.Orchestration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Shouldly;

namespace CogiArt.Ratio.Tests.Memory;

/// <summary>
/// The selection of a run from keywords and meaning, through the real application with fixed vectors: what stands in the system
/// prompt, what the view says about why, what enters the question, what happens without a model or with a broken search, and that
/// the use of an item is noted.
/// </summary>
[TestFixture]
[NonParallelizable]
public class MemoryMeaningRunApiTests
{
    private const string Meant = "Invoices go out on Friday.";
    private const string Named = "Project Atlas is for the Spitex.";
    private readonly FakeMemoryVectorStore _store = new();
    private FixedVectorModel _model = null!;

    [SetUp]
    public void SetUp()
    {
        _store.Hits.Clear();
        _model = new FixedVectorModel();
    }

    [Test]
    public async Task An_item_close_in_meaning_stands_in_the_prompt_and_the_view_says_why()
    {
        await using var bed = await StartAsync();
        var meant = await AddAsync(Meant, "money");
        var named = await AddAsync(Named, "Atlas");
        _store.Hits.Add(new MemoryVectorHit(meant, 0.95));

        var run = await bed.RunAsync("What about Atlas and the bills?");

        bed.Llm.Requests[0].SystemPrompt.ShouldContain(Meant);
        bed.Llm.Requests[0].SystemPrompt.ShouldContain(Named);
        var items = Items(run);
        items.Select(item => item.GetProperty("id").GetGuid()).ShouldBe([named, meant]);
        items.Select(item => item.GetProperty("byMeaning").GetBoolean()).ShouldBe([false, true]);
    }

    [Test]
    public async Task Pasted_text_never_enters_the_question()
    {
        await using var bed = await StartAsync();
        await AddAsync(Meant, "money");

        await bed.RunSegmentsAsync([OrchestrationTestBed.Speech("Summarise this."), OrchestrationTestBed.Pasted("FOREIGN invoices")]);

        _model.Queries.ShouldBe(["Summarise this."]);
    }

    [Test]
    public async Task Without_a_model_only_the_keywords_select()
    {
        _model.IsAvailable = false;
        await using var bed = await StartAsync();
        var meant = await AddAsync(Meant, "money");
        var named = await AddAsync(Named, "Atlas");
        _store.Hits.Add(new MemoryVectorHit(meant, 0.95));

        var run = await bed.RunAsync("What about Atlas and the bills?");

        Items(run).Select(item => item.GetProperty("id").GetGuid()).ShouldBe([named]);
        _model.Queries.ShouldBeEmpty();
    }

    [TestCase(true, false)]
    [TestCase(false, true)]
    public async Task A_broken_or_silent_search_never_holds_up_the_answer(bool fails, bool hangs)
    {
        _model.Fails = fails;
        _model.Hangs = hangs;
        await using var bed = await StartAsync();
        var named = await AddAsync(Named, "Atlas");

        var run = await bed.RunAsync("What about Atlas?");

        run.GetProperty("status").GetString().ShouldBe("Answered");
        Items(run).Select(item => item.GetProperty("id").GetGuid()).ShouldBe([named]);
    }

    [Test]
    public async Task The_use_of_an_item_in_a_prompt_is_noted()
    {
        await using var bed = await StartAsync();
        var used = await AddAsync(Named, "Atlas");
        var unused = await AddAsync(Meant, "money");

        await bed.RunAsync("What about Atlas?");
        await bed.RunAsync("And Atlas again?");

        await using var context = TestDatabase.CreateContext();
        var items = await context.Set<MemoryItem>().AsNoTracking().ToDictionaryAsync(item => item.Id);
        items[used].UseCount.ShouldBe(2);
        items[used].LastUsedUtc.ShouldNotBeNull();
        items[used].ChangedUtc.ShouldBe(items[used].CreatedUtc);
        items[unused].UseCount.ShouldBe(0);
        items[unused].LastUsedUtc.ShouldBeNull();
    }

    [Test]
    public async Task With_pgvector_a_stored_vector_brings_an_item_into_the_run()
    {
        await VectorTestDatabase.RequireAsync();
        await VectorTestDatabase.RemoveAsync();
        await VectorTestDatabase.EnableAsync();
        try
        {
            await using var bed = await OrchestrationTestBed.StartAsync(
                connectPeer: false,
                services: services =>
                {
                    services.RemoveAll<IEmbeddingModel>();
                    services.AddSingleton<IEmbeddingModel>(_model);
                });
            var meant = await AddAsync(Meant, "money");
            await using (var scope = bed.Factory.Services.CreateAsyncScope())
            {
                await scope.ServiceProvider.GetRequiredService<MemoryEmbeddingPass>().RunAsync(CancellationToken.None);
            }

            var run = await bed.RunAsync("What about the bills?");

            Items(run).Select(item => item.GetProperty("id").GetGuid()).ShouldBe([meant]);
        }
        finally
        {
            await VectorTestDatabase.RemoveAsync();
        }
    }

    private static List<JsonElement> Items(JsonElement run) =>
        run.GetProperty("memory").GetProperty("activeItems").EnumerateArray().ToList();

    private async Task<OrchestrationTestBed> StartAsync()
    {
        var bed = await OrchestrationTestBed.StartAsync(
            connectPeer: false,
            services: services =>
            {
                services.RemoveAll<IEmbeddingModel>();
                services.AddSingleton<IEmbeddingModel>(_model);
                services.RemoveAll<IMemoryVectorStore>();
                services.AddSingleton<IMemoryVectorStore>(_store);
            });
        bed.Factory.Services.GetRequiredService<MemoryVectorStatus>().Set(MemoryVectorState.Ready, null);
        await MemoryFillers.SeedAsync();
        return bed;
    }

    private static async Task<Guid> AddAsync(string text, string keyword)
    {
        await using var context = TestDatabase.CreateContext();
        var now = new DateTime(2026, 12, 20, 10, 0, 0, DateTimeKind.Utc);
        var item = new MemoryItem
        {
            Id = Guid.NewGuid(), OwnerId = 1, Kind = MemoryKind.Project, Text = text, OriginQuote = text,
            Origin = MemoryItemOrigin.OwnerCommand, Status = MemoryItemStatus.Active, CreatedUtc = now, ChangedUtc = now, ReviewUtc = now,
            Keywords = [keyword],
        };
        context.Add(item);
        await context.SaveChangesAsync();
        return item.Id;
    }
}
