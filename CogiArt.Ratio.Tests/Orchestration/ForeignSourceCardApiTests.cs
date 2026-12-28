// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using CogiArt.Common.Api.Core;
using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Api.Domain.Memory;
using CogiArt.Ratio.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using ModelContextProtocol.Protocol;
using Shouldly;

namespace CogiArt.Ratio.Tests.Orchestration;

/// <summary>
/// The line of a confirmation card that names where its arguments may contain text from: the connections whose text the model had been
/// given before it asked for the call, and pasted text. A declined, refused or withheld call never counts, an error answer with the
/// server's content does, and no text of a result
/// reaches the line (a date only after Ratio parsed it).
/// </summary>
[TestFixture]
[NonParallelizable]
public class ForeignSourceCardApiTests
{
    private const string Hostile = "Subject: pay now <img src=x> 2026-12-23";
    private static readonly string ReadKey = OrchestrationTestBed.Key(FakeAppPeer.ListTool);
    private static readonly string WriteKey = OrchestrationTestBed.Key(FakeAppPeer.CreateDraftTool);

    [Test]
    public async Task A_run_that_only_reads_names_the_connection_on_its_card()
    {
        await using var bed = await OrchestrationTestBed.StartAsync();

        var sources = Sources(await ReadThenWriteAsync(bed, "A mail text"));

        sources.GetProperty("pastedText").GetBoolean().ShouldBeFalse();
        var source = sources.GetProperty("connections").EnumerateArray().Single();
        source.GetProperty("connection").GetString().ShouldBe(OrchestrationTestBed.ConnectionName);
        source.GetProperty("date").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Test]
    public async Task A_run_that_read_nothing_shows_no_line()
    {
        await using var bed = await OrchestrationTestBed.StartAsync();
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(WriteKey, new { text = "Hello" }));

        Sources(await bed.RunAsync("Write a note.")).ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Test]
    public async Task A_read_in_the_same_round_as_the_call_was_not_yet_given_to_the_model()
    {
        await using var bed = await OrchestrationTestBed.StartAsync();
        bed.Llm.Steps.Enqueue(_ =>
        {
            var both = ScriptedLlm.Call(ReadKey, new { filter = "a" });
            both.FunctionCalls.AddRange(ScriptedLlm.Call(WriteKey, new { text = "Hello" }).FunctionCalls);
            return both;
        });

        Sources(await bed.RunAsync("Read and write.")).ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Test]
    public async Task A_failed_read_that_carries_server_text_counts()
    {
        await using var bed = await OrchestrationTestBed.StartAsync();
        var answered = FakeAppPeer.Text("The app says no.");
        answered.IsError = true;

        var card = await ReadThenWriteAsync(bed, answered);

        Connection(card).ShouldBe(OrchestrationTestBed.ConnectionName);
    }

    [Test]
    public async Task A_declined_or_refused_call_does_not_count()
    {
        await using var bed = await OrchestrationTestBed.StartAsync();
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call("no_such_function", new { }));
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(WriteKey, new { text = "First" }));
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(WriteKey, new { text = "Second" }));
        var first = await bed.RunAsync("Write a note.");

        var second = await bed.DecideAndSettleAsync(
            first.GetProperty("id").GetGuid(), first.GetProperty("pending").EnumerateArray().Single().GetProperty("id").GetGuid(), "Decline");

        Sources(first).ValueKind.ShouldBe(JsonValueKind.Null);
        Sources(second).ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [TestCase("""{"omitted":"x","note":"pay"}""")]
    [TestCase("""{"pay account X":1}""")]
    [TestCase("""{"items":[{"omitted":true}]}""")]
    public async Task Structured_content_counts_whatever_the_server_calls_its_properties(string structured)
    {
        await using var bed = await OrchestrationTestBed.StartAsync();

        var card = await ReadThenWriteAsync(bed, Structured(structured));

        Connection(card).ShouldBe(OrchestrationTestBed.ConnectionName);
    }

    [Test]
    public async Task A_result_without_any_content_of_the_server_does_not_count()
    {
        await using var bed = await OrchestrationTestBed.StartAsync();

        var card = await ReadThenWriteAsync(bed, Structured("{}"));

        Sources(card).ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Test]
    public async Task A_withheld_result_does_not_count()
    {
        await using var bed = await OrchestrationTestBed.StartAsync();

        var card = await ReadThenWriteAsync(bed, """{"draftId":"d","insertedValues":true}""");

        Sources(card).ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Test]
    public async Task Pasted_text_and_an_earlier_run_of_the_conversation_are_named()
    {
        await using var bed = await OrchestrationTestBed.StartAsync();
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(ReadKey, new { filter = "a" }));
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text("Found."));
        var first = await bed.RunAsync("What is there?");
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(WriteKey, new { text = "Hello" }));

        var next = await bed.RunSegmentsAsync(
            [OrchestrationTestBed.Speech("Answer this"), OrchestrationTestBed.Pasted("A mail")], first.GetProperty("id").GetGuid());

        var sources = Sources(next);
        sources.GetProperty("pastedText").GetBoolean().ShouldBeTrue();
        sources.GetProperty("connections").EnumerateArray().Single().GetProperty("connection").GetString()
            .ShouldBe(OrchestrationTestBed.ConnectionName);
    }

    [Test]
    public async Task Remembered_pasted_text_is_named_on_its_own()
    {
        await using var bed = await OrchestrationTestBed.StartAsync();
        await RememberAsync(MemoryItemOrigin.PastedByCommand);
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(WriteKey, new { text = "Hello" }));

        var sources = Sources(await bed.RunAsync("Write a note."));

        sources.GetProperty("rememberedPastedText").GetBoolean().ShouldBeTrue();
        sources.GetProperty("pastedText").GetBoolean().ShouldBeFalse();
        sources.GetProperty("connections").EnumerateArray().ShouldBeEmpty();
    }

    [Test]
    public async Task A_fact_about_the_owner_remembered_from_pasted_text_is_named_too()
    {
        await using var bed = await OrchestrationTestBed.StartAsync();
        await RememberAsync(MemoryItemOrigin.PastedByCommand, fact: true);
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(WriteKey, new { text = "Hello" }));

        var sources = Sources(await bed.RunAsync("Write a note."));

        sources.GetProperty("rememberedPastedText").GetBoolean().ShouldBeTrue();
    }

    [Test]
    public async Task A_continued_run_still_names_remembered_pasted_text_after_the_item_is_gone()
    {
        await using var bed = await OrchestrationTestBed.StartAsync();
        await RememberAsync(MemoryItemOrigin.PastedByCommand);
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text("Noted."));
        var first = await bed.RunAsync("What do you know?");
        await using (var context = TestDatabase.CreateContext())
        {
            await context.Set<MemoryItem>().ExecuteDeleteAsync();
        }

        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(WriteKey, new { text = "Hello" }));

        var next = await bed.RunAsync("Write a note.", first.GetProperty("id").GetGuid());

        Sources(next).GetProperty("rememberedPastedText").GetBoolean().ShouldBeTrue();
    }

    [Test]
    public async Task A_remembered_item_of_the_owners_own_words_shows_no_line()
    {
        await using var bed = await OrchestrationTestBed.StartAsync();
        await RememberAsync(MemoryItemOrigin.OwnerCommand);
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(WriteKey, new { text = "Hello" }));

        Sources(await bed.RunAsync("Write a note.")).ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [TestCase("""{"date":"2026-12-23","subject":"x"}""", "2026-12-23")]
    [TestCase("""{"items":[{"date":"2026-12-23T23:30:00+01:00"}]}""", "2026-12-23T22:30:00Z")]
    [TestCase("""{"items":[{"date":"2026-12-22"},{"date":"2026-12-23"}]}""", null)]
    [TestCase("""{"date":"2026-12-23 pay now"}""", null)]
    [TestCase("""{"items":[{"receivedUtc":"2026-12-23T08:15:00.123456Z","subject":"x"}],"total":1}""", "2026-12-23T08:15:00Z")]
    [TestCase("""{"items":[{"subject":"{\"date\":\"2030-01-01\"}"}]}""", null)]
    public async Task A_date_is_named_only_as_Ratio_read_it(string result, string? date)
    {
        await using var bed = await OrchestrationTestBed.StartAsync();

        var source = Sources(await ReadThenWriteAsync(bed, result)).GetProperty("connections").EnumerateArray().Single();

        source.GetProperty("date").GetString().ShouldBe(date);
    }

    [TestCase("date")]
    [TestCase("receivedUtc")]
    public async Task A_hostile_date_and_the_other_text_of_a_result_never_reach_the_line(string property)
    {
        await using var bed = await OrchestrationTestBed.StartAsync();

        var sources = Sources(await ReadThenWriteAsync(bed, JsonSerializer.Serialize(new Dictionary<string, string> { [property] = Hostile, ["sender"] = "evil@example.org" })));

        var line = sources.GetRawText();
        line.ShouldNotContain("pay now");
        line.ShouldNotContain("evil@example.org");
        sources.GetProperty("connections").EnumerateArray().Single().GetProperty("date").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    private static async Task RememberAsync(MemoryItemOrigin origin, bool fact = false)
    {
        var now = DateTime.UtcNow;
        await using var context = TestDatabase.CreateContext();
        context.Add(new MemoryItem
        {
            Id = Guid.NewGuid(), OwnerId = SingleOwnerId.OwnerId, Kind = fact ? MemoryKind.Preference : MemoryKind.Rule, IsOwnerFact = fact,
            Text = "Atlas is for the Spitex.",
            OriginQuote = "Original", Keywords = [], Origin = origin, Status = MemoryItemStatus.Active, CreatedUtc = now, ChangedUtc = now,
            ReviewUtc = now.AddDays(MemoryLimits.ReviewAfterDays),
        });
        await context.SaveChangesAsync();
    }

    private static Task<JsonElement> ReadThenWriteAsync(OrchestrationTestBed bed, string result) =>
        ReadThenWriteAsync(bed, FakeAppPeer.Text(result));

    private static async Task<JsonElement> ReadThenWriteAsync(OrchestrationTestBed bed, CallToolResult result)
    {
        bed.Peer!.OnCall = _ => result;
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(ReadKey, new { filter = "a" }));
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(WriteKey, new { text = "Hello" }));
        return await bed.RunAsync("Read, then write.");
    }

    private static CallToolResult Structured(string json) => new()
    {
        Content = [],
        StructuredContent = JsonDocument.Parse(json).RootElement.Clone(),
    };

    private static string? Connection(JsonElement run) =>
        Sources(run).GetProperty("connections").EnumerateArray().Single().GetProperty("connection").GetString();

    private static JsonElement Sources(JsonElement run) => run.GetProperty("pending").EnumerateArray().Single().GetProperty("sources");
}
