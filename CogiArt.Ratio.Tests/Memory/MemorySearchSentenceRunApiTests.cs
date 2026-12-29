// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using CogiArt.Common.Api.Llm.Providers;
using CogiArt.Ratio.Api.Application.Memory;
using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Api.Domain.Memory;
using CogiArt.Ratio.Tests.Integration;
using CogiArt.Ratio.Tests.Orchestration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Shouldly;

namespace CogiArt.Ratio.Tests.Memory;

/// <summary>
/// The search sentence through the real application with fixed vectors: what it brings into a run, what the view says, that neither
/// it nor the messages are kept anywhere, and which messages reach the call.
/// </summary>
[TestFixture]
[NonParallelizable]
public class MemorySearchSentenceRunApiTests
{
    private const string Meant = "Invoices go out on Friday.";
    private const string Sentence = "ZZSENTENCE the Spitex invoices are sent on a weekday.";
    private readonly FakeMemoryVectorStore _store = new();
    private IReadOnlyList<Guid> _fillers = [];

    [SetUp]
    public void SetUp()
    {
        _store.Hits.Clear();
        _store.HitsPerSearch.Clear();
    }

    [Test]
    public async Task An_item_only_the_sentence_finds_is_in_the_prompt_and_nothing_keeps_the_sentence()
    {
        using var logs = new CapturingLoggerProvider();
        await using var bed = await StartAsync(logs);
        var meant = await AddMeantAsync();
        bed.Llm.SentenceStep = _ => ScriptedLlm.Text(Sentence);

        var first = await bed.RunAsync("About the Spitex.");
        await bed.MemorySettledAsync(first.GetProperty("id").GetGuid());
        OnlyTheSentenceFinds(meant);
        var run = await bed.RunAsync("And their bills?", first.GetProperty("id").GetGuid());
        var settled = await bed.MemorySettledAsync(run.GetProperty("id").GetGuid());
        await bed.IdleAsync();

        first.GetProperty("memory").GetProperty("searchSentenceUsed").GetBoolean().ShouldBeFalse();
        settled.GetProperty("memory").GetProperty("searchSentenceUsed").GetBoolean().ShouldBeTrue();
        Ids(run).ShouldContain(meant);
        bed.Llm.SentenceRequests.ShouldHaveSingleItem().Message
            .ShouldBe("Earlier messages:\n1. About the Spitex.\nNewest message:\nAnd their bills?");
        settled.GetRawText().ShouldNotContain("ZZSENTENCE");
        logs.AllText.ShouldNotContain("ZZSENTENCE");
        logs.AllText.ShouldContain("Search sentence: ");
        bed.Llm.AllText.ShouldNotContain("ZZSENTENCE");
        bed.PassLlm.AllText.ShouldNotContain("ZZSENTENCE");
        await using var context = TestDatabase.CreateContext();
        var stored = await context.Database.SqlQueryRaw<string>("SELECT data::text AS \"Value\" FROM conversation_runs").ToListAsync();
        stored.Count.ShouldBe(2);
        stored.ShouldAllBe(data => !data.Contains("ZZSENTENCE", StringComparison.Ordinal));
    }

    [Test]
    public async Task Another_conversation_never_reaches_the_call()
    {
        await using var bed = await StartAsync();
        var other = await bed.RunAsync("OTHERCONVERSATION words.");
        await bed.MemorySettledAsync(other.GetProperty("id").GetGuid());

        var first = await bed.RunAsync("About the Spitex.");
        await bed.MemorySettledAsync(first.GetProperty("id").GetGuid());

        bed.Llm.SentenceRequests.ShouldBeEmpty();

        await bed.RunAsync("And their bills?", first.GetProperty("id").GetGuid());

        bed.Llm.SentenceRequests.ShouldHaveSingleItem().Message.ShouldNotContain("OTHERCONVERSATION");
    }

    [Test]
    public async Task A_message_with_a_pasted_section_stays_out_and_as_the_newest_means_no_call()
    {
        await using var bed = await StartAsync();
        var first = await bed.RunAsync("About the Spitex.");
        var id = first.GetProperty("id").GetGuid();
        await bed.MemorySettledAsync(id);

        var mixed = await bed.RunSegmentsAsync(
            [OrchestrationTestBed.Speech("Summarise this."), OrchestrationTestBed.Pasted("FOREIGN")], id);
        await bed.MemorySettledAsync(mixed.GetProperty("id").GetGuid());

        bed.Llm.SentenceRequests.ShouldBeEmpty();
        mixed.GetProperty("memory").GetProperty("searchSentenceUsed").GetBoolean().ShouldBeFalse();

        await bed.RunAsync("And their bills?", mixed.GetProperty("id").GetGuid());

        bed.Llm.SentenceRequests.ShouldHaveSingleItem().Message
            .ShouldBe("Earlier messages:\n1. About the Spitex.\nNewest message:\nAnd their bills?");
    }

    [Test]
    public async Task A_message_whose_run_was_cancelled_before_the_model_answered_stays_out()
    {
        await using var bed = await StartAsync();
        var first = await RunAnsweredAsync(bed, "About the Spitex.");
        using var gate = new ManualResetEventSlim();
        bed.Llm.Steps.Enqueue(_ =>
        {
            gate.Wait(TimeSpan.FromSeconds(20));
            return ScriptedLlm.Text("Too late");
        });
        var started = await bed.StartRunAsync("CANCELLED words.", first);
        await bed.CancelAsync(started.GetProperty("id").GetGuid());
        gate.Set();
        var cancelled = (await bed.SettledAsync(started)).GetProperty("id").GetGuid();
        await bed.IdleAsync();

        await bed.RunAsync("And their bills?", cancelled);

        bed.Llm.SentenceRequests[^1].Message.ShouldBe("Earlier messages:\n1. About the Spitex.\nNewest message:\nAnd their bills?");
    }

    [Test]
    public async Task A_message_whose_run_failed_stays_out()
    {
        await using var bed = await StartAsync();
        var first = await RunAnsweredAsync(bed, "About the Spitex.");
        bed.Llm.Steps.Enqueue(_ => new LLMProviderResponse { Success = false });
        var failed = await RunAnsweredAsync(bed, "FAILED words.", first);

        await bed.RunAsync("And their bills?", failed);

        bed.Llm.SentenceRequests[^1].Message.ShouldBe("Earlier messages:\n1. About the Spitex.\nNewest message:\nAnd their bills?");
    }

    [Test]
    public async Task Going_on_from_an_older_run_also_takes_the_later_answered_message()
    {
        await using var bed = await StartAsync();
        var first = await RunAnsweredAsync(bed, "About the Spitex.");
        await RunAnsweredAsync(bed, "And the choir?", first);

        await bed.RunAsync("And their bills?", first);

        bed.Llm.SentenceRequests[^1].Message
            .ShouldBe("Earlier messages:\n1. About the Spitex.\n2. And the choir?\nNewest message:\nAnd their bills?");
    }

    [Test]
    public async Task After_a_restart_answered_messages_still_go_in_and_pasted_ones_still_stay_out()
    {
        await using var bed = await StartAsync();
        var first = await RunAnsweredAsync(bed, "About the Spitex.");
        var mixed = await bed.RunSegmentsAsync(
            [OrchestrationTestBed.Speech("Summarise this."), OrchestrationTestBed.Pasted("FOREIGN")], first);
        await bed.MemorySettledAsync(mixed.GetProperty("id").GetGuid());
        await bed.RestartAsync();
        bed.Factory.Services.GetRequiredService<MemoryVectorStatus>().Set(MemoryVectorState.Ready, null);

        await bed.RunAsync("And their bills?", mixed.GetProperty("id").GetGuid());

        bed.Llm.SentenceRequests[^1].Message.ShouldBe("Earlier messages:\n1. About the Spitex.\nNewest message:\nAnd their bills?");
    }

    [Test]
    public async Task The_pause_holds_across_scopes()
    {
        await using var bed = await StartAsync();
        await using (var scope = bed.Factory.Services.CreateAsyncScope())
        {
            var pause = scope.ServiceProvider.GetRequiredService<MemorySearchSentencePause>();
            for (var call = 0; call < MemoryMeaningLimits.SentenceMissesBeforePause; call++)
            {
                pause.Missed(ScriptedLlm.ModelId);
            }
        }

        await using var other = bed.Factory.Services.CreateAsyncScope();
        other.ServiceProvider.GetRequiredService<MemorySearchSentencePause>().Holds(ScriptedLlm.ModelId).ShouldBeTrue();
    }

    [Test]
    public void A_view_without_the_field_reads_as_not_used()
    {
        const string Stored = """{"state":"Done","activeItems":[],"offered":[],"stored":[],"capReached":false,"mayContradict":[]}""";
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web) { Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() } };

        JsonSerializer.Deserialize<RunMemoryView>(Stored, options)!.SearchSentenceUsed.ShouldBeFalse();
    }

    private static async Task<Guid> RunAnsweredAsync(OrchestrationTestBed bed, string message, Guid? continueRunId = null)
    {
        var id = (await bed.RunAsync(message, continueRunId)).GetProperty("id").GetGuid();
        await bed.MemorySettledAsync(id);
        await bed.IdleAsync();
        return id;
    }

    private void OnlyTheSentenceFinds(Guid meant)
    {
        List<MemoryVectorHit> newestAlone = [.. _store.Hits];
        newestAlone.Add(new MemoryVectorHit(meant, 0.01));
        List<MemoryVectorHit> sentence = [new MemoryVectorHit(meant, 0.95), .. _store.Hits];
        _store.HitsPerSearch.AddRange([.. Enumerable.Repeat(newestAlone, _store.Searches + 1), sentence]);
    }

    private async Task<OrchestrationTestBed> StartAsync(CapturingLoggerProvider? logs = null)
    {
        var bed = await OrchestrationTestBed.StartAsync(
            connectPeer: false,
            services: services =>
            {
                services.RemoveAll<IEmbeddingModel>();
                services.AddSingleton<IEmbeddingModel>(new FixedVectorModel());
                services.RemoveAll<IMemoryVectorStore>();
                services.AddSingleton<IMemoryVectorStore>(_store);
                if (logs is not null)
                {
                    services.AddSingleton<ILoggerProvider>(logs);
                }
            });
        bed.Factory.Services.GetRequiredService<MemoryVectorStatus>().Set(MemoryVectorState.Ready, null);
        _fillers = await MemoryFillers.SeedAsync();
        _store.Hits.AddRange(_fillers.Select((id, index) => new MemoryVectorHit(id, 0.5 - index / 100.0)));
        return bed;
    }

    private static async Task<Guid> AddMeantAsync()
    {
        await using var context = TestDatabase.CreateContext();
        var now = new DateTime(2026, 12, 20, 10, 0, 0, DateTimeKind.Utc);
        var item = new MemoryItem
        {
            Id = Guid.NewGuid(), OwnerId = 1, Kind = MemoryKind.Project, Text = Meant, OriginQuote = Meant,
            Origin = MemoryItemOrigin.OwnerCommand, Status = MemoryItemStatus.Active, CreatedUtc = now, ChangedUtc = now, ReviewUtc = now,
            Keywords = ["money"],
        };
        context.Add(item);
        await context.SaveChangesAsync();
        return item.Id;
    }

    private static List<Guid> Ids(JsonElement run) =>
        run.GetProperty("memory").GetProperty("activeItems").EnumerateArray().Select(item => item.GetProperty("id").GetGuid()).ToList();
}
