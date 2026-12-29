// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net.Http.Json;
using System.Text.Json;
using CogiArt.Common.Api.Core;
using CogiArt.Ratio.Api.Application.Memory;
using CogiArt.Ratio.Api.Domain.Memory;
using CogiArt.Ratio.Tests.Integration;
using CogiArt.Ratio.Tests.Orchestration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Ratio.Tests.Memory;

/// <summary>
/// What the program itself does with a fact about the owner, whatever the model says: pasted text stays marked, no postal code or
/// phone number is kept, a short own word counts, and a No blocks only what it was said to.
/// </summary>
[TestFixture]
[NonParallelizable]
public class MemoryFactCheckTests
{
    private const string Mark = " (source: " + MemoryTexts.PastedOriginMark + ")";

    [Test]
    public async Task A_fact_changed_with_pasted_text_reaches_the_model_marked_as_pasted()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        var candidate = await AddCandidateAsync(bed, "The owner likes hiking.", "I like hiking", null);
        (await bed.Client.PostAsJsonAsync($"api/memory/candidates/{candidate}/decision", new { decision = "Accept" })).EnsureSuccessStatusCode();
        await using var context = TestDatabase.CreateContext();
        var item = await context.Set<MemoryItem>().Select(row => row.Id).SingleAsync();
        (await bed.Client.PutAsJsonAsync($"api/memory/items/{item}", new { text = "Mail text.", textKind = "Pasted" })).EnsureSuccessStatusCode();

        await bed.RunAsync("Something unrelated");

        bed.Llm.Requests[^1].SystemPrompt.ShouldContain("- Mail text." + Mark);
    }

    [Test]
    public async Task A_suggestion_changed_with_pasted_text_reaches_the_model_marked_as_pasted()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        var candidate = await AddCandidateAsync(bed, "The owner likes hiking.", "I like hiking", null);
        (await bed.Client.PostAsJsonAsync($"api/memory/candidates/{candidate}/decision", new { decision = "Change", text = "Mail text.", textKind = "Pasted" }))
            .EnsureSuccessStatusCode();

        await bed.RunAsync("Something unrelated");

        bed.Llm.Requests[^1].SystemPrompt.ShouldContain("- Mail text." + Mark);
    }

    [Test]
    public async Task A_postal_code_is_taken_out_of_a_fact_of_a_house_field_and_a_phone_number_drops_the_fact()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);

        var offered = await OfferedAsync(bed, "I live in Burgdorf and call me",
            Fact("The owner lives in 3400 Burgdorf.", "I live in Burgdorf", "Town"),
            Fact("The owner's number is 079 123 45 67.", "call me", null));

        offered.ShouldBe(["The owner lives in Burgdorf."]);
    }

    [Test]
    public async Task A_short_own_word_is_enough_for_a_fact()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);

        var offered = await OfferedAsync(bed, "Eva", Fact("The owner is called Eva.", "Eva", "Name"));

        offered.ShouldBe(["The owner is called Eva."]);
    }

    [Test]
    public async Task A_rejected_fact_blocks_the_same_sentence_only_for_the_same_field()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        var rejected = await AddCandidateAsync(bed, "The owner lives in Thun.", "I live in Thun, Switzerland", AboutOwnerField.Town);
        await using (var context = TestDatabase.CreateContext())
        {
            await context.Set<MemoryCandidate>().Where(row => row.Id == rejected)
                .ExecuteUpdateAsync(set => set.SetProperty(row => row.Status, MemoryCandidateStatus.Rejected));
        }

        var offered = await OfferedAsync(bed, "I live in Thun, Switzerland",
            Fact("Thun is where the owner lives.", "I live in Thun, Switzerland", "Town"),
            Fact("The owner lives in Switzerland.", "I live in Thun, Switzerland", "Country"),
            Fact("The owner has a flat.", "I live in Thun, Switzerland", null));

        offered.ShouldBe(["The owner lives in Switzerland.", "The owner has a flat."], ignoreOrder: true);
    }

    [Test]
    public void The_pass_is_told_to_split_town_and_country_and_to_take_a_word_for_a_gender()
    {
        MemoryTexts.PassInstructions.ShouldContain("Give the town and the country as separate entries.");
        MemoryTexts.PassInstructions.ShouldContain("A single word that names only a gender is a fact with aboutField Gender.");
        MemoryTexts.PassInstructions.ShouldContain("From a single proper name alone, guess nothing.");
    }

    [Test]
    public async Task A_fact_in_German_loses_postal_code_and_phone_number_too()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);

        var offered = await OfferedAsync(bed, "Ich wohne in Burgdorf, ruf mich an",
            Fact("Wohnt in 3400 Burgdorf", "Ich wohne in Burgdorf", "Town"),
            Fact("Hat die Nummer 079 123 45 67", "ruf mich an", null));

        offered.ShouldBe(["Wohnt in Burgdorf"]);
    }

    [Test]
    public void The_pass_writes_facts_in_the_owners_language_and_everything_else_in_English()
    {
        MemoryTexts.PassInstructions.ShouldContain(
            "For a fact about the owner (aboutOwner = true) the text is in the language of the owner's sentence, short and without a subject");
        MemoryTexts.PassInstructions.ShouldContain("For every other entry the text is one short sentence in English");
        MemoryTexts.PassInstructions.ShouldNotContain("text one short English sentence");
    }

    private static async Task<List<string>> OfferedAsync(OrchestrationTestBed bed, string message, params string[] entries)
    {
        bed.PassLlm.Steps.Enqueue(_ => ScriptedLlm.Text("{\"entries\":[" + string.Join(",", entries) + "]}"));
        var run = await bed.RunAsync(message);
        var memory = (await bed.MemorySettledAsync(run.GetProperty("id").GetGuid())).GetProperty("memory");
        return memory.GetProperty("offered").EnumerateArray().Select(card => card.GetProperty("proposedText").GetString()!).ToList();
    }

    private static string Fact(string text, string quote, string? field) =>
        JsonSerializer.Serialize(new { kind = "Preference", text, quote, command = false, aboutOwner = true, aboutField = field });

    private static async Task<Guid> AddCandidateAsync(OrchestrationTestBed bed, string text, string quote, AboutOwnerField? field)
    {
        await using var scope = bed.Factory.Services.CreateAsyncScope();
        var candidate = await scope.ServiceProvider.GetRequiredService<IMemoryStore>().AddCandidateAsync(
            new MemoryCandidate
            {
                Id = Guid.NewGuid(), OwnerId = SingleOwnerId.OwnerId, Kind = MemoryKind.Preference, ProposedText = text, OriginQuote = quote,
                Status = MemoryCandidateStatus.Waiting, CreatedUtc = DateTime.UtcNow, ExpiresUtc = DateTime.UtcNow.AddDays(1),
                IsOwnerFact = true, AboutField = field,
            },
            CancellationToken.None);
        return candidate!.Id;
    }
}
