// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CogiArt.Common.Api.Core;
using CogiArt.Ratio.Api.Application.Memory;
using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Api.Domain.Memory;
using CogiArt.Ratio.Api.Infrastructure.Persistence.Memory;
using CogiArt.Ratio.Tests.Integration;
using CogiArt.Ratio.Tests.Orchestration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Shouldly;

namespace CogiArt.Ratio.Tests.Memory;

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
        await MemoryFillers.SeedAsync();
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

    [Test]
    public async Task A_project_named_in_speech_enters_the_prompt_and_the_run_view()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        var project = await AddItemAsync("Project Atlas is for the Spitex.", MemoryItemStatus.Active, MemoryKind.Project, ["Atlas"]);

        var run = await bed.RunAsync("Wie steht es um Atlas?");

        var prompt = bed.Llm.Requests[0].SystemPrompt;
        prompt.ShouldContain(MemoryTexts.SelectedBlockHeading);
        prompt.ShouldContain("Project: Project Atlas is for the Spitex. (source: the owner on");
        var item = run.GetProperty("memory").GetProperty("activeItems").EnumerateArray().Single();
        item.GetProperty("id").GetGuid().ShouldBe(project);
        item.GetProperty("kind").GetString().ShouldBe(nameof(MemoryKind.Project));
        item.GetProperty("matchedKeywords").EnumerateArray().Select(keyword => keyword.GetString()).ShouldBe(["Atlas"]);
        run.GetProperty("memory").GetProperty("selectionCapped").GetBoolean().ShouldBeFalse();
        run.GetProperty("memory").GetProperty("pastedKeywordsSkipped").GetBoolean().ShouldBeFalse();
    }

    [Test]
    public async Task An_always_on_item_carries_its_kind_and_no_matched_keywords()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        await AddItemAsync("Address customers formally.", MemoryItemStatus.Active);

        var run = await bed.RunAsync("Write to Mrs Muster");

        var item = run.GetProperty("memory").GetProperty("activeItems").EnumerateArray().Single();
        item.GetProperty("kind").GetString().ShouldBe(nameof(MemoryKind.Rule));
        item.GetProperty("matchedKeywords").GetArrayLength().ShouldBe(0);
    }

    [Test]
    public async Task A_project_named_only_in_pasted_text_stays_out_and_sets_the_hint()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        await MemoryFillers.SeedAsync();
        await AddItemAsync("Project Atlas is for the Spitex.", MemoryItemStatus.Active, MemoryKind.Project, ["Atlas"]);

        var run = await bed.RunSegmentsAsync([OrchestrationTestBed.Speech("Answer this mail"), OrchestrationTestBed.Pasted("Dear sir, about Atlas")]);

        bed.Llm.Requests[0].SystemPrompt.ShouldNotContain(MemoryTexts.SelectedBlockHeading);
        bed.Llm.Requests[0].SystemPrompt.ShouldNotContain("Project Atlas is for the Spitex.");
        run.GetProperty("memory").GetProperty("activeItems").GetArrayLength().ShouldBe(0);
        run.GetProperty("memory").GetProperty("pastedKeywordsSkipped").GetBoolean().ShouldBeTrue();
    }

    [Test]
    public async Task A_project_named_only_in_the_old_message_shape_stays_out()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        await MemoryFillers.SeedAsync();
        await AddItemAsync("Project Atlas is for the Spitex.", MemoryItemStatus.Active, MemoryKind.Project, ["Atlas"]);

        var started = await bed.Client.PostAsJsonAsync(OrchestrationTestBed.RunsPath, new { message = "Wie steht es um Atlas?" });
        var run = await bed.SettledAsync(JsonDocument.Parse(await started.Content.ReadAsStringAsync()).RootElement.Clone());

        bed.Llm.Requests[0].SystemPrompt.ShouldNotContain(MemoryTexts.SelectedBlockHeading);
        run.GetProperty("memory").GetProperty("activeItems").GetArrayLength().ShouldBe(0);
        run.GetProperty("memory").GetProperty("pastedKeywordsSkipped").GetBoolean().ShouldBeTrue();
    }

    [Test]
    public async Task A_project_named_only_in_the_models_answer_of_the_previous_run_stays_out()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        await MemoryFillers.SeedAsync();
        await AddItemAsync("Project Atlas is for the Spitex.", MemoryItemStatus.Active, MemoryKind.Project, ["Atlas"]);
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text("Atlas is due soon."));
        var first = await bed.RunAsync("Wie steht es?");

        var second = await bed.RunAsync("und die Abgabe?", first.GetProperty("id").GetGuid());

        bed.Llm.Requests.ShouldAllBe(request => !request.SystemPrompt.Contains(MemoryTexts.SelectedBlockHeading));
        second.GetProperty("memory").GetProperty("activeItems").GetArrayLength().ShouldBe(0);
    }

    [Test]
    public async Task A_follow_up_keeps_the_project_named_earlier_in_the_conversation()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        await AddItemAsync("Project Atlas is for the Spitex.", MemoryItemStatus.Active, MemoryKind.Project, ["Atlas"]);
        var first = await bed.RunAsync("Wie steht es um Atlas?");

        var second = await bed.RunAsync("und die Abgabe?", first.GetProperty("id").GetGuid());

        bed.Llm.Requests[^1].SystemPrompt.ShouldContain("Project Atlas is for the Spitex.");
        var item = second.GetProperty("memory").GetProperty("activeItems").EnumerateArray().Single();
        item.GetProperty("matchedKeywords").EnumerateArray().Select(keyword => keyword.GetString()).ShouldBe(["Atlas"]);
    }

    [Test]
    public async Task More_matches_than_fit_set_selection_capped()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        await MemoryFillers.SeedAsync();
        for (var index = 0; index <= MemoryLimits.SelectedMaxItems; index++)
        {
            await AddItemAsync($"Project {index} fact.", MemoryItemStatus.Active, MemoryKind.Project, ["Atlas"]);
        }

        var run = await bed.RunAsync("Wie steht es um Atlas?");

        run.GetProperty("memory").GetProperty("activeItems").GetArrayLength().ShouldBe(MemoryLimits.SelectedMaxItems);
        run.GetProperty("memory").GetProperty("selectionCapped").GetBoolean().ShouldBeTrue();
    }

    [Test]
    public async Task A_selected_item_withdrawn_after_the_run_is_no_longer_listed()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        var project = await AddItemAsync("Project Atlas is for the Spitex.", MemoryItemStatus.Active, MemoryKind.Project, ["Atlas"]);
        var run = (await bed.RunAsync("Wie steht es um Atlas?")).GetProperty("id").GetGuid();
        (await bed.ReadAsync(run)).GetProperty("memory").GetProperty("activeItems").GetArrayLength().ShouldBe(1);

        (await bed.Client.PostAsync($"/api/memory/items/{project}/withdraw", null)).StatusCode.ShouldBe(HttpStatusCode.OK);

        (await bed.ReadAsync(run)).GetProperty("memory").GetProperty("activeItems").GetArrayLength().ShouldBe(0);
    }

    [Test]
    public async Task A_failing_selection_leaves_out_both_blocks_and_says_the_memory_is_unavailable()
    {
        var logger = new CapturingLogger<OrchestrationRunLoop>();
        await using var bed = await OrchestrationTestBed.StartAsync(
            connectPeer: false,
            services: services =>
            {
                services.AddSingleton<ILogger<OrchestrationRunLoop>>(logger);
                services.RemoveAll<IMemoryStore>();
                services.AddScoped<IMemoryStore>(provider => new PoisonedKeywordsMemoryStore(ActivatorUtilities.CreateInstance<MemoryStore>(provider)));
            });
        await AddItemAsync("Address customers formally.", MemoryItemStatus.Active);

        var run = await bed.RunAsync("Wie steht es um Atlas?");

        run.GetProperty("status").GetString().ShouldBe(nameof(OrchestrationRunStatus.Answered));
        var memory = run.GetProperty("memory");
        memory.GetProperty("state").GetString().ShouldBe(nameof(RunMemoryState.Unavailable));
        memory.GetProperty("activeItems").GetArrayLength().ShouldBe(0);
        bed.Llm.Requests[0].SystemPrompt.ShouldNotContain(MemoryTexts.PromptBlockHeading);
        bed.Llm.Requests[0].SystemPrompt.ShouldNotContain(MemoryTexts.SelectedBlockHeading);
        logger.Messages.ShouldContain(entry => entry.Level == LogLevel.Warning && entry.Message.Contains(nameof(ArgumentNullException), StringComparison.Ordinal));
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
