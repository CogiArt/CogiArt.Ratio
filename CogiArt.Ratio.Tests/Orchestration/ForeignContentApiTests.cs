// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using CogiArt.Common.Api.Core;
using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Api.Domain.Memory;
using CogiArt.Ratio.Tests.Integration;
using Shouldly;

namespace CogiArt.Ratio.Tests.Orchestration;

/// <summary>
/// The flag <c>foreignContent</c> of a run's view, which makes the UI mark an answer before it reads it aloud: set once anything that
/// is not the owner's own words entered the conversation (pasted text or a call of a tool), kept for the runs that continue it, not set
/// for a conversation of the owner's words alone.
/// </summary>
[TestFixture]
[NonParallelizable]
public class ForeignContentApiTests
{
    private static readonly string ReadKey = OrchestrationTestBed.Key(FakeAppPeer.ListTool);

    [Test]
    public async Task The_owners_own_words_are_not_foreign()
    {
        await using var bed = await OrchestrationTestBed.StartAsync();
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text("Hello."));

        var run = await bed.RunAsync("Hi.");

        Foreign(run).ShouldBeFalse();
    }

    [Test]
    public async Task A_read_of_an_app_marks_the_run_and_the_runs_that_continue_it()
    {
        await using var bed = await OrchestrationTestBed.StartAsync();
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(ReadKey, new { filter = "a" }));
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text("Found."));
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text("As I said."));

        var first = await bed.RunAsync("What is there?");
        var next = await bed.RunAsync("Say it again.", first.GetProperty("id").GetGuid());

        Foreign(first).ShouldBeTrue();
        Foreign(next).ShouldBeTrue();
    }

    [Test]
    public async Task Pasted_text_marks_the_run()
    {
        await using var bed = await OrchestrationTestBed.StartAsync();
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text("Read."));

        var run = await bed.RunSegmentsAsync([OrchestrationTestBed.Speech("Read this"), OrchestrationTestBed.Pasted("A mail")]);

        Foreign(run).ShouldBeTrue();
    }

    [TestCase(MemoryKind.Rule, MemoryItemOrigin.PastedByCommand, "Hi.", true)]
    [TestCase(MemoryKind.Project, MemoryItemOrigin.PastedByCommand, "What about Atlas?", true)]
    [TestCase(MemoryKind.Project, MemoryItemOrigin.PastedByCommand, "Hi.", false)]
    [TestCase(MemoryKind.Rule, MemoryItemOrigin.OwnerCommand, "Hi.", false)]
    [TestCase(MemoryKind.Rule, MemoryItemOrigin.Proposed, "Hi.", false)]
    [TestCase(MemoryKind.Rule, (MemoryItemOrigin)99, "Hi.", true)]
    public async Task A_remembered_item_of_pasted_origin_in_the_prompt_marks_the_run(
        MemoryKind kind, MemoryItemOrigin origin, string message, bool foreign)
    {
        await using var bed = await OrchestrationTestBed.StartAsync();
        await RememberAsync(kind, origin);
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text("Hello."));

        var run = await bed.RunAsync(message);

        Foreign(run).ShouldBe(foreign);
    }

    private static async Task RememberAsync(MemoryKind kind, MemoryItemOrigin origin)
    {
        var now = DateTime.UtcNow;
        await using var context = TestDatabase.CreateContext();
        context.Add(new MemoryItem
        {
            Id = Guid.NewGuid(), OwnerId = SingleOwnerId.OwnerId, Kind = kind, Text = "Atlas is for the Spitex.", OriginQuote = "Original",
            Keywords = ["Atlas"], Origin = origin, Status = MemoryItemStatus.Active, CreatedUtc = now, ChangedUtc = now,
            ReviewUtc = now.AddDays(MemoryLimits.ReviewAfterDays),
        });
        await context.SaveChangesAsync();
    }

    private static bool Foreign(JsonElement run) => run.GetProperty("foreignContent").GetBoolean();
}
