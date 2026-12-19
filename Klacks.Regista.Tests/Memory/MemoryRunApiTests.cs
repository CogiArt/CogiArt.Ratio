// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.Core;
using Klacks.Regista.Api.Application.Memory;
using Klacks.Regista.Api.Application.Orchestration;
using Klacks.Regista.Api.Domain.Constants;
using Klacks.Regista.Api.Domain.Memory;
using Klacks.Regista.Tests.Integration;
using Klacks.Regista.Tests.Orchestration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Shouldly;

namespace Klacks.Regista.Tests.Memory;

/// <summary>
/// The owner's active items take effect in a run: they stand in the system prompt and the run view names them (id and text); a
/// withdrawn item does not apply. When the memory cannot be read at run start, the run still answers, without the block, and its view
/// says the memory was not available.
/// </summary>
[TestFixture]
[NonParallelizable]
public class MemoryRunApiTests
{
    [Test]
    public async Task Active_items_stand_in_the_system_prompt_and_the_view_names_them()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        var active = await AddItemAsync("Address customers formally.", MemoryItemStatus.Active);
        await AddItemAsync("Old withdrawn rule.", MemoryItemStatus.Withdrawn);

        var run = await bed.RunAsync("Write to Mrs Muster");

        run.GetProperty("status").GetString().ShouldBe(nameof(OrchestrationRunStatus.Answered));
        bed.Llm.Requests[0].SystemPrompt.ShouldContain(MemoryTexts.PromptBlockHeading);
        bed.Llm.Requests[0].SystemPrompt.ShouldContain("- Address customers formally.");
        bed.Llm.Requests[0].SystemPrompt.ShouldNotContain("Old withdrawn rule.");
        var items = run.GetProperty("memory").GetProperty("activeItems").EnumerateArray().ToList();
        items.Select(item => item.GetProperty("id").GetGuid()).ShouldBe([active]);
        items.Select(item => item.GetProperty("text").GetString()).ShouldBe(["Address customers formally."]);
    }

    [Test]
    public async Task An_active_project_never_stands_in_the_always_on_block()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        await AddItemAsync("Address customers formally.", MemoryItemStatus.Active);
        await AddItemAsync("Project Atlas is for the Spitex.", MemoryItemStatus.Active, MemoryKind.Project, ["Atlas"]);

        var run = await bed.RunAsync("Write to Mrs Muster");

        run.GetProperty("status").GetString().ShouldBe(nameof(OrchestrationRunStatus.Answered));
        var prompt = bed.Llm.Requests[0].SystemPrompt;
        prompt.ShouldContain("- Address customers formally.");
        prompt.ShouldNotContain("Project Atlas is for the Spitex.");
        prompt.ShouldNotContain(MemoryTexts.SelectedBlockHeading);
        run.GetProperty("memory").GetProperty("activeItems").EnumerateArray().Select(item => item.GetProperty("text").GetString())
            .ShouldBe(["Address customers formally."]);
    }

    [Test]
    public async Task The_view_names_the_owners_original_sentence_of_each_active_item()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        await AddItemAsync("Address customers formally.", MemoryItemStatus.Active);

        var run = await bed.RunAsync("Write to Mrs Muster");

        var item = run.GetProperty("memory").GetProperty("activeItems").EnumerateArray().Single();
        item.GetProperty("originQuote").GetString().ShouldBe("Original: Address customers formally.");
    }

    [Test]
    public async Task Without_the_memory_the_run_answers_without_the_block_and_says_so()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(
            connectPeer: false,
            services: services =>
            {
                services.RemoveAll<IMemoryStore>();
                services.AddScoped<IMemoryStore, FailingMemoryStore>();
            });
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text("Hello"));

        var run = await bed.RunAsync("Hi");

        run.GetProperty("status").GetString().ShouldBe(nameof(OrchestrationRunStatus.Answered));
        run.GetProperty("memory").GetProperty("state").GetString().ShouldBe(nameof(RunMemoryState.Unavailable));
        run.GetProperty("memory").GetProperty("activeItems").GetArrayLength().ShouldBe(0);
        bed.Llm.Requests[0].SystemPrompt.ShouldNotContain(MemoryTexts.PromptBlockHeading);
    }

    private static async Task<Guid> AddItemAsync(
        string text, MemoryItemStatus status, MemoryKind kind = MemoryKind.Rule, IReadOnlyList<string>? keywords = null)
    {
        var now = DateTime.UtcNow;
        var item = new MemoryItem
        {
            Id = Guid.NewGuid(), OwnerId = SingleOwnerId.OwnerId, Kind = kind, Text = text, OriginQuote = "Original: " + text,
            Origin = MemoryItemOrigin.OwnerCommand, Status = status, CreatedUtc = now, ChangedUtc = now,
            ReviewUtc = now.AddDays(MemoryLimits.ReviewAfterDays), Keywords = keywords?.ToList() ?? [],
        };
        await using var context = TestDatabase.CreateContext();
        context.Add(item);
        await context.SaveChangesAsync();
        return item.Id;
    }
}
