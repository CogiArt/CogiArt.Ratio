// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;
using CogiArt.Common.Api.AboutMe;
using CogiArt.Common.Api.Core;
using CogiArt.Ratio.Api.Application.Memory;
using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Api.Domain.Memory;
using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Tests.Integration;
using CogiArt.Ratio.Tests.Orchestration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Shouldly;

namespace CogiArt.Ratio.Tests.Memory;

/// <summary>
/// Facts about the owner: every fact the pass model delivers becomes a suggestion (the limits on entries and offers do not count
/// them), a command never activates one, a field "About me" holds is neither proposed nor sent, and the confirmed ones reach every
/// run without a keyword, never more than 20.
/// </summary>
[TestFixture]
[NonParallelizable]
public class MemoryOwnerFactApiTests
{
    private const string Speech = "Ich bin Schreinerin. Ich habe einen Hund. Ich spiele Klarinette. Ich gehe früh ins Bett. Ich plane eine Reise.";

    private static readonly (string Text, string Quote)[] Facts =
    [
        ("The owner is a carpenter.", "Ich bin Schreinerin"),
        ("The owner has a dog.", "Ich habe einen Hund"),
        ("The owner plays the clarinet.", "Ich spiele Klarinette"),
        ("The owner goes to bed early.", "Ich gehe früh ins Bett"),
        ("The owner plans a trip.", "Ich plane eine Reise"),
    ];

    [Test]
    public async Task Every_delivered_fact_is_offered_as_a_suggestion_and_none_is_activated()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        bed.PassLlm.Steps.Enqueue(_ => ScriptedLlm.Text(Output(Facts.Select((fact, index) => Fact(fact.Text, fact.Quote, command: index == 0)))));

        var run = await bed.RunAsync(Speech);
        var memory = (await bed.MemorySettledAsync(Id(run))).GetProperty("memory");

        memory.GetProperty("stored").GetArrayLength().ShouldBe(0);
        var offered = memory.GetProperty("offered").EnumerateArray().ToList();
        offered.Select(card => card.GetProperty("proposedText").GetString()).ShouldBe(Facts.Select(fact => fact.Text), ignoreOrder: true);
        offered.ShouldAllBe(card => card.GetProperty("isFact").GetBoolean());
    }

    [Test]
    public async Task A_field_that_about_me_does_not_hold_is_proposed_with_that_field()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        bed.PassLlm.Steps.Enqueue(_ => ScriptedLlm.Text(Output([Fact("The owner lives in Thun.", "Ich wohne in Thun", false, "Town")])));

        var run = await bed.RunAsync("Ich wohne in Thun.");
        await bed.MemorySettledAsync(Id(run));

        await using var scope = bed.Factory.Services.CreateAsyncScope();
        var waiting = await scope.ServiceProvider.GetRequiredService<IMemoryStore>().WaitingCandidatesAsync(SingleOwnerId.OwnerId, CancellationToken.None);
        var proposed = waiting.ShouldHaveSingleItem();
        proposed.IsOwnerFact.ShouldBeTrue();
        proposed.AboutField.ShouldBe(AboutOwnerField.Town);
    }

    [Test]
    public async Task A_field_that_about_me_holds_is_neither_proposed_nor_sent()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false, services: collection =>
        {
            collection.RemoveAll<IAboutMeReader>();
            collection.AddScoped<IAboutMeReader, EveryDetailReader>();
        });
        await SeedFactAsync(bed, "The owner lives in Burgdorf.", AboutOwnerField.Town);
        await SeedFactAsync(bed, "The owner likes hiking.", null);
        bed.PassLlm.Steps.Enqueue(_ => ScriptedLlm.Text(Output([Fact("The owner lives in Thun.", "Ich wohne in Thun", false, "Town")])));

        var run = await bed.RunAsync("Ich wohne in Thun.");
        var memory = (await bed.MemorySettledAsync(Id(run))).GetProperty("memory");

        memory.GetProperty("offered").GetArrayLength().ShouldBe(0);
        var prompt = bed.Llm.Requests[0].SystemPrompt;
        prompt.ShouldContain("- The owner likes hiking.");
        prompt.ShouldNotContain("Burgdorf");
    }

    [TestCase(true, false, 1)]
    [TestCase(false, false, 2)]
    [TestCase(true, true, 2)]
    public async Task Paired_with_a_house_within_reach_a_field_of_about_me_gets_no_card_but_the_button(bool paired, bool unreachable, int cards)
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false, services: collection =>
        {
            collection.RemoveAll<IAboutMeReader>();
            collection.AddScoped<IAboutMeReader>(_ => new EmptyHouseReader(unreachable));
        });
        await HouseLink.AddAsync(paired);
        bed.PassLlm.Steps.Enqueue(_ => ScriptedLlm.Text(Output(
        [
            Fact("The owner lives in Zzmusterfeld.", "Dreitausendsiebennundneunzig Zzmusterfeld", false, "Town"),
            Fact("The owner has a dog.", "Ich habe einen Hund", false),
        ])));

        var run = await bed.RunAsync("Dreitausendsiebennundneunzig Zzmusterfeld. Ich habe einen Hund.");
        var view = await bed.MemorySettledAsync(Id(run));

        view.GetProperty("memory").GetProperty("offered").GetArrayLength().ShouldBe(cards);
        view.GetProperty("memory").GetProperty("state").GetString().ShouldBe("Done");
        view.GetProperty("aboutMeOffered").GetBoolean().ShouldBe(paired && !unreachable);
        bed.PassLlm.PrefillRequests.ShouldBeEmpty();
    }

    private const string JobQuestion = "Was machst du beruflich, oder was hast du früher gemacht?";
    private const string PastimeQuestion = "Und womit verbringst du deine Zeit am liebsten?";

    [TestCase(JobQuestion, null, "Occupation", true, false, 0)]
    [TestCase(PastimeQuestion, null, "Hobby", true, false, 0)]
    [TestCase(JobQuestion, "Wozu?", "Occupation", true, false, 0)]
    [TestCase(JobQuestion, null, "Occupation", true, true, 1)]
    [TestCase(JobQuestion, null, "Occupation", false, false, 1)]
    [TestCase(JobQuestion, null, "Hobby", true, false, 1)]
    [TestCase(JobQuestion, null, null, true, false, 1)]
    [TestCase("Womit kann ich helfen?", null, "Occupation", true, false, 1)]
    public async Task A_job_or_pastime_the_getting_to_know_asked_for_gets_no_card_while_about_me_takes_it(
        string question, string? counterQuestion, string? field, bool paired, bool command, int cards)
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false, services: collection =>
        {
            collection.RemoveAll<IAboutMeReader>();
            collection.AddScoped<IAboutMeReader>(_ => new EmptyHouseReader(false));
        });
        await HouseLink.AddAsync(paired);
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text(question));
        var last = Id(await bed.RunAsync("Hallo"));
        if (counterQuestion is not null)
        {
            bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text("Damit ich passende Beispiele nehme. Es geht auch ohne."));
            last = Id(await bed.RunAsync(counterQuestion, last));
        }

        await bed.MemorySettledAsync(last);
        bed.PassLlm.Steps.Enqueue(_ => ScriptedLlm.Text(Output([Fact("Zzarbeitet im Garten.", "Ich arbeite im Garten", command, field)])));
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text("Danke."));

        var view = await bed.MemorySettledAsync(Id(await bed.RunAsync("Ich arbeite im Garten.", last)));

        view.GetProperty("memory").GetProperty("offered").GetArrayLength().ShouldBe(cards);
        view.GetProperty("memory").GetProperty("state").GetString().ShouldBe("Done");
    }

    [Test]
    public async Task An_answer_about_the_job_is_proposed_when_about_me_holds_another_one()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false, services: collection =>
        {
            collection.RemoveAll<IAboutMeReader>();
            collection.AddScoped<IAboutMeReader, EveryDetailReader>();
        });
        await HouseLink.AddAsync(true);
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text(JobQuestion));
        var asked = Id(await bed.RunAsync("Hallo"));
        await bed.MemorySettledAsync(asked);
        bed.PassLlm.Steps.Enqueue(_ => ScriptedLlm.Text(Output([Fact("Zzarbeitet seit 1990 im Garten.", "Ich arbeite im Garten", false, "Occupation")])));

        var view = await bed.MemorySettledAsync(Id(await bed.RunAsync("Ich arbeite im Garten.", asked)));

        view.GetProperty("memory").GetProperty("offered").GetArrayLength().ShouldBe(1);
        await using var context = TestDatabase.CreateContext();
        var stored = context.Set<MemoryCandidate>().Single();
        stored.AboutField.ShouldBeNull();
        stored.ProposedText.ShouldBe("Zzarbeitet seit 1990 im Garten.");
    }

    [Test]
    public async Task What_is_said_beside_the_pastime_keeps_its_card_and_the_button_comes_until_about_me_holds_the_pastime()
    {
        const string said = "Wandern mit meinem Hund Zzbello";
        var reader = new PastimeReader();
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false, services: collection =>
        {
            collection.RemoveAll<IAboutMeReader>();
            collection.AddScoped<IAboutMeReader>(_ => reader);
        });
        await HouseLink.AddAsync(true);
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text(PastimeQuestion));
        var last = Id(await bed.RunAsync("Hallo"));
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text("Damit ich passende Beispiele nehme. Es geht auch ohne."));
        last = Id(await bed.RunAsync("Wozu?", last));
        await bed.MemorySettledAsync(last);
        bed.PassLlm.Steps.Enqueue(_ => ScriptedLlm.Text(Output([Fact("Wandert gern.", said, false, "Hobby"), Fact("Hat einen Hund namens Zzbello.", said, false)])));
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text("Danke. Wenn dich an meiner Art etwas stört, sag es einfach."));

        var view = await bed.MemorySettledAsync(Id(await bed.RunAsync(said, last)));

        view.GetProperty("memory").GetProperty("offered").EnumerateArray().ShouldHaveSingleItem().GetRawText().ShouldContain("Zzbello");
        view.GetProperty("aboutMeOffered").GetBoolean().ShouldBeTrue();
        await bed.Client.PostAsync($"/api/conversations/{view.GetProperty("conversationId").GetGuid()}/about-me", null);
        bed.PassLlm.PrefillRequests.ShouldHaveSingleItem().Message.ShouldContain($"[answer to the question about Hobby] {said}");
        reader.Pastime = "Wandern";
        (await bed.ReadAsync(Id(view))).GetProperty("aboutMeOffered").GetBoolean().ShouldBeFalse();
    }

    // The note knows only the card, which the text on what goes to the AI provider says in as many words.
    [Test]
    public async Task A_gender_confirmed_only_in_the_memory_goes_along_together_with_the_note_that_none_was_stated()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        await SeedFactAsync(bed, "The owner is a woman.", AboutOwnerField.Gender);

        await bed.RunAsync("Write to Mrs Muster");

        var prompt = bed.Llm.Requests[0].SystemPrompt;
        prompt.ShouldContain("The owner is a woman.");
        prompt.ShouldContain(AboutMePrompt.NeutralGenderSentence);
    }

    [Test]
    public async Task Confirmed_facts_reach_every_run_and_never_more_than_twenty()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        for (var index = 0; index < MemoryLimits.OwnerFactsMaxItems; index++)
        {
            (await SeedFactAsync(bed, $"Fact number {index:00}.", null)).ShouldBe(MemoryOutcome.Done);
        }

        (await SeedFactAsync(bed, "Fact too many.", null)).ShouldBe(MemoryOutcome.CapReached);

        await bed.RunAsync("Something unrelated");

        var prompt = bed.Llm.Requests[^1].SystemPrompt;
        prompt.ShouldContain(MemoryTexts.FactsBlockHeading);
        prompt.ShouldContain("- Fact number 00.");
        prompt.ShouldContain("- Fact number 19.");
        prompt.ShouldNotContain("Fact too many");
    }

    [Test]
    public async Task Sending_a_fact_along_does_not_count_as_use()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        await SeedFactAsync(bed, "The owner likes hiking.", null);

        var run = await bed.RunAsync("Something unrelated");
        await bed.MemorySettledAsync(Id(run));

        await using var context = TestDatabase.CreateContext();
        var item = context.Set<MemoryItem>().Single();
        item.UseCount.ShouldBe(0);
        item.LastUsedUtc.ShouldBeNull();
    }

    [Test]
    public void The_facts_block_holds_the_newest_facts_within_count_and_length()
    {
        var many = Enumerable.Range(0, MemoryLimits.OwnerFactsMaxItems + 5)
            .Select(index => new MemoryItem { Text = $"Fact {index:00}." }).ToList();
        var long_ = Enumerable.Range(0, MemoryLimits.OwnerFactsMaxItems)
            .Select(_ => new MemoryItem { Text = new string('x', MemoryLimits.ItemMaxChars) }).ToList();

        var block = MemoryFactsBlock.Build(many, TimeZoneInfo.Utc);
        block.Included.Count.ShouldBe(MemoryLimits.OwnerFactsMaxItems);
        block.Text.ShouldNotContain("Fact 04.");
        block.Text.ShouldContain("Fact 24.");
        MemoryFactsBlock.Build(long_, TimeZoneInfo.Utc).Text.Length.ShouldBeLessThanOrEqualTo(MemoryLimits.OwnerFactsBlockMaxChars + MemoryTexts.FactsBlockHeading.Length + 1);
        MemoryFactsBlock.Build([], TimeZoneInfo.Utc).Text.ShouldBeEmpty();
    }

    [Test]
    public void A_fact_carries_the_day_it_was_said_in_the_owners_zone()
    {
        var zone = TimeZoneInfo.CreateCustomTimeZone("plus-one", TimeSpan.FromHours(1), null, null);
        var fact = new MemoryItem { Text = "Hat morgen Sitzung.", CreatedUtc = new DateTime(2026, 12, 30, 23, 30, 0, DateTimeKind.Utc) };

        MemoryFactsBlock.Build([fact], zone).Text.ShouldEndWith("\n- Hat morgen Sitzung. (said on 2026-12-31)\n");
    }

    [Test]
    public void The_dates_push_no_fact_out_that_filled_the_block_without_them()
    {
        const int limitWithoutDates = 6_000;
        const int lineWithoutDate = limitWithoutDates / MemoryLimits.OwnerFactsMaxItems;
        var facts = Enumerable.Range(0, MemoryLimits.OwnerFactsMaxItems)
            .Select(index => new MemoryItem { Text = $"{index:00}" + new string('x', lineWithoutDate - 5) }).ToList();
        facts.Sum(fact => string.Format(CultureInfo.InvariantCulture, MemoryTexts.PromptBlockLine, fact.Text).Length + 1).ShouldBe(limitWithoutDates);

        var block = MemoryFactsBlock.Build(facts, TimeZoneInfo.Utc);

        block.Included.Count.ShouldBe(facts.Count);
        block.Text.Length.ShouldBe(MemoryTexts.FactsBlockHeading.Length + 1 + MemoryLimits.OwnerFactsBlockMaxChars);
        MemoryFactsBlock.Fits(facts.Select(fact => fact.Text).ToList()).ShouldBeTrue();
        MemoryFactsBlock.Fits([.. facts.Skip(1).Select(fact => fact.Text), facts[0].Text + "x"]).ShouldBeFalse();
        (MemoryLimits.SendAllMaxChars - MemoryLimits.OwnerFactsDatesMaxChars).ShouldBe(MemoryLimits.BlockMaxChars + MemoryLimits.SelectedBlockMaxChars);
    }

    [Test]
    public async Task A_full_block_of_facts_stays_whole_and_a_fact_can_still_be_edited()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        for (var index = 0; index < MemoryLimits.OwnerFactsMaxItems; index++)
        {
            (await SeedFactAsync(bed, $"{index:00}" + new string('x', 295), null)).ShouldBe(MemoryOutcome.Done);
        }

        await bed.RunAsync("Something unrelated");

        var prompt = bed.Llm.Requests[^1].SystemPrompt;
        prompt.Split("(said on ").Length.ShouldBe(MemoryLimits.OwnerFactsMaxItems + 1);
        await using var scope = bed.Factory.Services.CreateAsyncScope();
        var memory = scope.ServiceProvider.GetRequiredService<IMemoryStore>();
        var first = (await memory.ActiveItemsAsync(SingleOwnerId.OwnerId, CancellationToken.None))[0];
        (await memory.ChangeItemAsync(SingleOwnerId.OwnerId, first.Id, "ab" + new string('y', 295), MessageSegmentKind.Speech, null, null, CancellationToken.None))
            .ShouldBe(MemoryOutcome.Done);
    }

    [Test]
    public void The_entry_limit_does_not_count_facts()
    {
        var facts = Facts.Select(fact => Fact(fact.Text, fact.Quote, false));

        MemoryPassParser.Parse(Output(facts)).ShouldNotBeNull().Count.ShouldBe(Facts.Length);
        var ordinary = "{\"kind\":\"Preference\",\"text\":\"a.\",\"quote\":\"aaaa\",\"command\":false}";
        MemoryPassParser.Parse(Output([ordinary, ordinary, ordinary, ordinary])).ShouldBeNull();
    }

    [Test]
    public async Task A_discarded_fact_is_counted_in_the_log_without_content()
    {
        var logger = new CapturingLogger<MemoryPass>();
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false, services: collection =>
            collection.AddSingleton<ILogger<MemoryPass>>(logger));
        bed.PassLlm.Steps.Enqueue(_ => ScriptedLlm.Text(Output([Fact("The owner is a secret agent.", "never said this", false)])));

        var run = await bed.RunAsync("Hallo zusammen.");
        await bed.MemorySettledAsync(Id(run));

        var message = logger.Messages.Select(entry => entry.Message).Single(text => text.Contains("discarded", StringComparison.Ordinal));
        message.ShouldBe("Memory pass: 1 of 1 entries discarded");
    }

    private static async Task<MemoryOutcome> SeedFactAsync(OrchestrationTestBed bed, string text, AboutOwnerField? field)
    {
        await using var scope = bed.Factory.Services.CreateAsyncScope();
        var store = scope.ServiceProvider.GetRequiredService<IMemoryStore>();
        var candidate = await store.AddCandidateAsync(
            new MemoryCandidate
            {
                Id = Guid.NewGuid(), OwnerId = SingleOwnerId.OwnerId, Kind = MemoryKind.Preference, ProposedText = text, OriginQuote = text,
                Status = MemoryCandidateStatus.Waiting, CreatedUtc = DateTime.UtcNow, ExpiresUtc = DateTime.UtcNow.AddDays(1),
                IsOwnerFact = true, AboutField = field,
            },
            CancellationToken.None);
        var result = await store.ActivateItemAsync(
            new MemoryActivation(
                SingleOwnerId.OwnerId, MemoryKind.Preference, text, text, MemoryItemOrigin.Proposed, candidate!.Id, MemoryCandidateStatus.Accepted, null, []),
            CancellationToken.None);
        return result.Outcome;
    }

    private static Guid Id(JsonElement run) => run.GetProperty("id").GetGuid();

    private static string Fact(string text, string quote, bool command, string? field = null) =>
        $"{{\"kind\":\"Preference\",\"text\":\"{text}\",\"quote\":\"{quote}\",\"command\":{(command ? "true" : "false")},\"aboutOwner\":true," +
        $"\"aboutField\":{(field is null ? "null" : $"\"{field}\"")}}}";

    private static string Output(IEnumerable<string> entries) => "{\"entries\":[" + string.Join(",", entries) + "]}";
}
