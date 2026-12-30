// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net.Http.Json;
using System.Text.Json;
using CogiArt.Ratio.Api.Application.Memory;
using CogiArt.Ratio.Api.Domain.Constants;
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
    private const string Rule = "Never send anything on Sundays.";
    private const string Preference = "Answer me briefly.";
    private const int Fillers = MemoryLimits.SendAllMaxItems + 1;
    private IReadOnlyList<Guid> _fillers = [];
    private readonly FakeMemoryVectorStore _store = new();
    private FixedVectorModel _model = null!;

    [SetUp]
    public void SetUp()
    {
        _store.Hits.Clear();
        _store.HitsPerSearch.Clear();
        _model = new FixedVectorModel();
    }

    [Test]
    public async Task An_item_close_in_meaning_stands_in_the_prompt_and_the_view_says_why()
    {
        await using var bed = await StartAsync();
        var meant = await AddAsync(Meant, "money");
        var named = await AddAsync(Named, "Atlas");
        _store.Hits.Add(new MemoryVectorHit(meant, 0.95));
        AddFillerHits();

        var run = await bed.RunAsync("What about Atlas and the bills?");

        bed.Llm.Requests[0].SystemPrompt.ShouldContain(Meant);
        bed.Llm.Requests[0].SystemPrompt.ShouldContain(Named);
        var items = Items(run);
        items.Count.ShouldBe(MemoryMeaningLimits.OfferMaxItems + 1);
        items.Take(2).Select(item => item.GetProperty("id").GetGuid()).ShouldBe([named, meant]);
        items.Take(2).Select(item => item.GetProperty("byMeaning").GetBoolean()).ShouldBe([false, true]);
        items.Skip(2).Select(item => item.GetProperty("id").GetGuid()).ShouldBe(_fillers.Take(MemoryMeaningLimits.OfferMaxItems - 1));
    }

    [Test]
    public async Task A_kept_heard_card_leaves_the_next_typed_run_unforeign_and_is_found_by_meaning()
    {
        await using var bed = await StartAsync();
        bed.PassLlm.Steps.Enqueue(_ => ScriptedLlm.Text(
            "{\"entries\":[{\"kind\":\"Project\",\"text\":\"Hosting is at Hetzner.\",\"quote\":\"merk dir: Hosting bei Hetzner\",\"command\":true,\"keywords\":[\"Hosting\"]}]}"));
        var heard = await bed.RunSegmentsAsync([new { kind = "Heard", text = "merk dir: Hosting bei Hetzner" }]);
        var card = (await bed.MemorySettledAsync(heard.GetProperty("id").GetGuid()))
            .GetProperty("memory").GetProperty("offered")[0].GetProperty("id").GetGuid();
        (await bed.Client.PostAsJsonAsync($"/api/memory/candidates/{card}/decision", new { decision = "Accept" })).EnsureSuccessStatusCode();
        Guid kept;
        await using (var context = TestDatabase.CreateContext())
        {
            kept = (await context.Set<MemoryItem>().SingleAsync(item => item.Text == "Hosting is at Hetzner.")).Id;
        }

        _store.Hits.Add(new MemoryVectorHit(kept, 0.95));
        AddFillerHits();

        var run = await bed.RunAsync("Where do the servers stand?");

        run.GetProperty("foreignContent").GetBoolean().ShouldBeFalse();
        Items(run).Single(item => item.GetProperty("id").GetGuid() == kept).GetProperty("byMeaning").GetBoolean().ShouldBeTrue();
    }

    [Test]
    public async Task The_twenty_first_item_switches_to_the_offer()
    {
        await using var bed = await StartAsync();
        AddFillerHits();

        var run = await bed.RunAsync("What about the bills?");

        Ids(run).ShouldBe(_fillers.Take(MemoryMeaningLimits.OfferMaxItems));
        var prompt = bed.Llm.Requests[0].SystemPrompt;
        for (var index = MemoryMeaningLimits.OfferMaxItems; index < Fillers; index++)
        {
            prompt.ShouldNotContain($"Filler {index}.");
        }
    }

    [Test]
    public async Task Twenty_items_all_go_along_and_no_question_is_embedded()
    {
        await using var bed = await StartAsync(fillers: false);
        for (var index = 0; index < MemoryLimits.SendAllMaxItems; index++)
        {
            _store.Hits.Add(new MemoryVectorHit(await AddAsync($"Entry {index}.", "zzentry"), 0.5));
        }

        var searchesBefore = _store.Searches;

        var run = await bed.RunAsync("What about the bills?");

        Items(run).Count.ShouldBe(MemoryLimits.SendAllMaxItems);
        _model.Queries.ShouldBeEmpty();
        _store.Searches.ShouldBe(searchesBefore);
    }

    [Test]
    public async Task Twenty_items_that_do_not_fit_together_are_offered_by_meaning()
    {
        await using var bed = await StartAsync(fillers: false);
        for (var index = 0; index < MemoryLimits.SendAllMaxItems; index++)
        {
            var text = $"Long {index:00} " + new string('x', 280);
            _store.Hits.Add(new MemoryVectorHit(await AddAsync(text, "zzlong"), 0.9 - index / 100.0));
        }

        var run = await bed.RunAsync("What about the bills?");

        Items(run).Count.ShouldBe(MemoryMeaningLimits.OfferMaxItems);
        Items(run).ShouldAllBe(item => item.GetProperty("byMeaning").GetBoolean());
    }

    [Test]
    public async Task Rules_and_preferences_are_in_the_prompt_above_twenty_items()
    {
        await using var bed = await StartAsync();
        var rule = await AddAsync(Rule, null, MemoryKind.Rule);
        var preference = await AddAsync(Preference, null, MemoryKind.Preference);
        _store.Hits.Add(new MemoryVectorHit(rule, 0.99));
        _store.Hits.Add(new MemoryVectorHit(preference, 0.98));
        AddFillerHits();

        var run = await bed.RunAsync("What about the bills?");

        bed.Llm.Requests[0].SystemPrompt.ShouldContain(Rule);
        bed.Llm.Requests[0].SystemPrompt.ShouldContain(Preference);
        Items(run).Count(item => item.GetProperty("byMeaning").GetBoolean()).ShouldBe(MemoryMeaningLimits.OfferMaxItems);
    }

    [Test]
    public async Task A_follow_up_asks_with_and_without_the_previous_message()
    {
        await using var bed = await StartAsync();
        AddFillerHits();

        var first = await bed.RunAsync("About the bills.");
        await bed.MemorySettledAsync(first.GetProperty("id").GetGuid());
        await bed.RunAsync("And now?", first.GetProperty("id").GetGuid());

        _model.Queries.ShouldBe(["About the bills.", "And now?", "About the bills. And now?"]);
    }

    [Test]
    public async Task An_item_near_only_together_with_the_previous_message_is_in_the_prompt_of_a_follow_up()
    {
        await using var bed = await StartAsync();
        var meant = await AddAsync(Meant, "money");
        AddFillerHits();
        List<MemoryVectorHit> newestAlone = [.. _store.Hits, new MemoryVectorHit(meant, 0.01)];
        List<MemoryVectorHit> withPrevious = [new MemoryVectorHit(meant, 0.95), .. _store.Hits];
        var first = await bed.RunAsync("About the bills.");
        await bed.MemorySettledAsync(first.GetProperty("id").GetGuid());
        _store.HitsPerSearch.AddRange([.. Enumerable.Repeat(newestAlone, _store.Searches + 1), withPrevious]);

        var run = await bed.RunAsync("And now?", first.GetProperty("id").GetGuid());

        Ids(first).ShouldNotContain(meant);
        Ids(run).Count.ShouldBe(MemoryMeaningLimits.OfferMaxItems);
        Ids(run).ShouldContain(meant);
        bed.Llm.Requests.ShouldContain(request => request.SystemPrompt.Contains(Meant, StringComparison.Ordinal));
    }

    [Test]
    public async Task An_item_only_offered_is_not_counted_as_used()
    {
        await using var bed = await StartAsync();
        var named = await AddAsync(Named, "Atlas");
        var meant = await AddAsync(Meant, "money");
        _store.Hits.Add(new MemoryVectorHit(meant, 0.95));
        AddFillerHits();

        var run = await bed.RunAsync("What about Atlas?");
        await bed.MemorySettledAsync(run.GetProperty("id").GetGuid());

        Ids(run).ShouldContain(meant);
        await using var context = TestDatabase.CreateContext();
        var items = await context.Set<MemoryItem>().AsNoTracking().ToDictionaryAsync(item => item.Id);
        items[named].UseCount.ShouldBe(1);
        items[meant].UseCount.ShouldBe(0);
        items[meant].LastUsedUtc.ShouldBeNull();
        items.Values.Sum(item => item.UseCount).ShouldBe(1);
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
                    services.AddSingleton<IEmbeddingModel>(new FakeEmbeddingModel());
                });
            var meant = await AddAsync(Meant, "money");
            await MemoryFillers.SeedAsync();
            await using (var scope = bed.Factory.Services.CreateAsyncScope())
            {
                var pass = scope.ServiceProvider.GetRequiredService<MemoryEmbeddingPass>();
                while ((await pass.RunAsync(CancellationToken.None)).More)
                {
                }
            }

            var run = await bed.RunAsync("When do invoices go out?");

            var first = Items(run)[0];
            first.GetProperty("id").GetGuid().ShouldBe(meant);
            first.GetProperty("byMeaning").GetBoolean().ShouldBeTrue();
            Items(run).Count.ShouldBe(MemoryMeaningLimits.OfferMaxItems);
        }
        finally
        {
            await VectorTestDatabase.RemoveAsync();
        }
    }

    private static List<JsonElement> Items(JsonElement run) =>
        run.GetProperty("memory").GetProperty("activeItems").EnumerateArray().ToList();

    private static List<Guid> Ids(JsonElement run) => Items(run).Select(item => item.GetProperty("id").GetGuid()).ToList();

    private void AddFillerHits() =>
        _store.Hits.AddRange(_fillers.Select((id, index) => new MemoryVectorHit(id, 0.5 - index / 100.0)));

    private async Task<OrchestrationTestBed> StartAsync(bool fillers = true)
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
        _fillers = fillers ? await MemoryFillers.SeedAsync() : [];
        return bed;
    }

    private static async Task<Guid> AddAsync(string text, string? keyword, MemoryKind kind = MemoryKind.Project)
    {
        await using var context = TestDatabase.CreateContext();
        var now = new DateTime(2026, 12, 20, 10, 0, 0, DateTimeKind.Utc);
        var item = new MemoryItem
        {
            Id = Guid.NewGuid(), OwnerId = 1, Kind = kind, Text = text, OriginQuote = text,
            Origin = MemoryItemOrigin.OwnerCommand, Status = MemoryItemStatus.Active, CreatedUtc = now, ChangedUtc = now, ReviewUtc = now,
            Keywords = keyword is null ? [] : [keyword],
        };
        context.Add(item);
        await context.SaveChangesAsync();
        return item.Id;
    }
}
