// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using CogiArt.Ratio.Api.Application.Memory;
using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Api.Domain.Memory;
using CogiArt.Ratio.Tests.Integration;
using CogiArt.Ratio.Tests.Orchestration;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Ratio.Tests.Memory;

/// <summary>
/// Up to 20 entries all go with every run, without a keyword; pasted ones and everything above the limits still need one, and being
/// sent along is no use of an item.
/// </summary>
[TestFixture]
[NonParallelizable]
public class MemorySendAllApiTests
{
    private const string Unrelated = "Something unrelated";

    [Test]
    public async Task Few_entries_all_go_along_and_only_a_named_one_counts_as_used()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        await SeedAsync(bed, "Atlas ships in May.", "Atlas");
        await SeedAsync(bed, "Borealis is paused.", "Borealis");

        var run = await bed.RunAsync("How is Atlas?");
        await bed.MemorySettledAsync(run.GetProperty("id").GetGuid());

        var prompt = bed.Llm.Requests[0].SystemPrompt;
        prompt.ShouldContain("Atlas ships in May.");
        prompt.ShouldContain("Borealis is paused.");
        await using var context = TestDatabase.CreateContext();
        var used = context.Set<MemoryItem>().ToDictionary(item => item.Text, item => item.UseCount);
        used["Atlas ships in May."].ShouldBe(1);
        used["Borealis is paused."].ShouldBe(0);
    }

    [Test]
    public async Task An_entry_of_pasted_text_still_needs_its_keyword()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        await SeedAsync(bed, "Pasted plan for Borealis.", "Borealis", MemoryItemOrigin.PastedByCommand);

        await bed.RunAsync(Unrelated);
        bed.Llm.Requests[^1].SystemPrompt.ShouldNotContain("Pasted plan");

        await bed.RunAsync("How is Borealis?");
        bed.Llm.Requests[^1].SystemPrompt.ShouldContain("Pasted plan");
    }

    [Test]
    public async Task With_more_than_twenty_entries_the_keyword_selection_of_six_applies()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        for (var index = 0; index <= MemoryLimits.SendAllMaxItems; index++)
        {
            await SeedAsync(bed, $"Entry number {index:00}.", "Atlas");
        }

        await bed.RunAsync(Unrelated);
        bed.Llm.Requests[^1].SystemPrompt.ShouldNotContain("Entry number");

        await bed.RunAsync("How is Atlas?");
        var prompt = bed.Llm.Requests[^1].SystemPrompt;
        prompt.Split("Entry number").Length.ShouldBe(MemoryLimits.SelectedMaxItems + 1);
    }

    [Test]
    public async Task Entries_that_do_not_fit_together_need_a_keyword()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        for (var index = 0; index < MemoryLimits.SendAllMaxItems; index++)
        {
            await SeedAsync(bed, $"Long {index:00} " + new string('x', 280), "Atlas", quote: new string('q', 200));
        }

        await bed.RunAsync(Unrelated);

        bed.Llm.Requests[^1].SystemPrompt.ShouldNotContain("Long 00");
    }

    private static async Task SeedAsync(
        OrchestrationTestBed bed, string text, string keyword, MemoryItemOrigin origin = MemoryItemOrigin.OwnerCommand, string quote = "q")
    {
        await using var scope = bed.Factory.Services.CreateAsyncScope();
        var result = await scope.ServiceProvider.GetRequiredService<IMemoryStore>().ActivateItemAsync(
            new MemoryActivation(SingleOwnerId.OwnerId, MemoryKind.Project, text, quote, origin, null, null, null, [keyword]),
            CancellationToken.None);
        result.Outcome.ShouldBe(MemoryOutcome.Done);
    }
}
