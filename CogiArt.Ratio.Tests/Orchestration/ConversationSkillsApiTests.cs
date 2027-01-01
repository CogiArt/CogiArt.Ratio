// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using CogiArt.Common.Api.AboutMe;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Preferences;
using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Api.Domain.Memory;
using CogiArt.Ratio.Tests.Integration;
using CogiArt.Ratio.Tests.Memory;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Shouldly;

namespace CogiArt.Ratio.Tests.Orchestration;

/// <summary>
/// Which runs get the conversation skills: only with the switch on, the stored UI language German and nothing foreign in the
/// conversation; and what the state says about the offer, read from the stored conversation.
/// </summary>
[TestFixture]
[NonParallelizable]
public class ConversationSkillsApiTests
{
    private const string SkillsKey = RatioOrchestrationOptions.SectionName + ":" + nameof(RatioOrchestrationOptions.ConversationSkills);
    private const string HistoryKey = RatioOrchestrationOptions.SectionName + ":" + nameof(RatioOrchestrationOptions.MaxHistoryMessages);
    private const string Offer = "Dazu habe ich höchstens fünf kurze Fragen. Darf ich fragen?";
    private static readonly Dictionary<string, string?> On = new() { [SkillsKey] = "true" };

    [Test]
    public async Task They_are_off_by_default()
    {
        await using var bed = await StartAsync(null);

        await bed.RunAsync("Hallo.");

        HasSkills(bed, 0).ShouldBeFalse();
    }

    [TestCase(UiLanguages.De, true)]
    [TestCase(UiLanguages.En, false)]
    [TestCase(null, false)]
    public async Task Only_the_stored_language_German_gets_them(string? language, bool expected)
    {
        await using var bed = await StartAsync(On, language);

        await bed.RunAsync("Hallo.");

        HasSkills(bed, 0).ShouldBe(expected);
    }

    [TestCase("Some AI", true)]
    [TestCase(null, false)]
    public async Task The_provider_of_the_run_is_named_when_it_is_known(string? name, bool named)
    {
        await using var bed = await StartAsync(On);
        bed.Llm.ResolvedName = name;

        await bed.RunAsync("Hallo.");

        HasSkills(bed, 0).ShouldBeTrue();
        Prompt(bed, 0).Contains(ConversationSkillsTexts.Provider + name + "\n", StringComparison.Ordinal).ShouldBe(named);
        Prompt(bed, 0).Contains(ConversationSkillsTexts.Provider, StringComparison.Ordinal).ShouldBe(named);
    }

    [TestCase(true, false, true)]
    [TestCase(true, true, false)]
    [TestCase(false, false, false)]
    public async Task The_button_to_about_me_is_named_only_when_the_card_will_stand_there(bool paired, bool unreachable, bool named)
    {
        await using var bed = await StartAsync(On, services: services =>
        {
            services.RemoveAll<IAboutMeReader>();
            services.AddScoped<IAboutMeReader>(_ => new EmptyHouseReader(unreachable));
        });
        await HouseLink.AddAsync(paired);
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text("Wo wohnst du? Postleitzahl, Ort und Land genügen."));
        var asked = (await bed.RunAsync("Hallo.")).GetProperty("id").GetGuid();
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text("Danke. Wenn dich an meiner Art etwas stört, sag es einfach."));
        var answered = await bed.RunAsync("Zzbeispielwil", asked);

        Prompt(bed, 0).ShouldContain(ConversationSkillsTexts.NoAboutMeButton);
        Prompt(bed, 1).Contains(ConversationSkillsTexts.AboutMeButton, StringComparison.Ordinal).ShouldBe(named);
        Prompt(bed, 1).Contains(ConversationSkillsTexts.AboutMeKept, StringComparison.Ordinal).ShouldBe(paired);
        if (named)
        {
            answered.GetProperty("aboutMeOffered").GetBoolean().ShouldBeTrue();
        }
    }

    [Test]
    public async Task The_offer_closes_for_the_whole_conversation_even_when_the_history_no_longer_holds_it()
    {
        await using var bed = await StartAsync(new Dictionary<string, string?>(On) { [HistoryKey] = "2" });
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text("Guten Tag."));
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text(Offer));

        Guid? last = null;
        foreach (var message in new[] { "Hallo.", "Danke.", "Später.", "Und jetzt?", "Gut." })
        {
            last = (await bed.RunAsync(message, last)).GetProperty("id").GetGuid();
        }

        await bed.RestartAsync();
        await bed.RunAsync("Noch da?", last);
        await bed.RunAsync("Hallo.");

        bed.Llm.Requests[5].ConversationHistory.ShouldAllBe(message => !message.Content.Contains(Offer));
        Enumerable.Range(0, 7).Select(index => Prompt(bed, index).Contains(ConversationSkillsTexts.OfferOpen, StringComparison.Ordinal))
            .ShouldBe([true, true, false, false, false, false, false]);
        Enumerable.Range(2, 5).ShouldAllBe(index => Prompt(bed, index).Contains(ConversationSkillsTexts.OfferSeen, StringComparison.Ordinal));
    }

    [Test]
    public async Task Once_offered_it_is_open_again_only_when_no_conversation_of_the_owner_holds_the_offer()
    {
        await using var bed = await StartAsync(On);
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text(Offer));
        var offered = (await bed.RunAsync("Hallo.")).GetProperty("id").GetGuid();
        await bed.RunAsync("Hallo.");

        (await bed.Client.DeleteAsync($"/api/conversations/{offered}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await bed.RunAsync("Hallo.");

        Enumerable.Range(0, 3).Select(index => Prompt(bed, index).Contains(ConversationSkillsTexts.OfferOpen, StringComparison.Ordinal))
            .ShouldBe([true, false, true]);
    }

    [Test]
    public async Task The_offer_in_a_conversation_of_another_owner_does_not_count()
    {
        await using var bed = await StartAsync(On);
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text(Offer));
        await bed.RunAsync("Hallo.");
        await using (var context = TestDatabase.CreateContext())
        {
            await context.Database.ExecuteSqlRawAsync("UPDATE conversation_runs SET owner_id = owner_id + 1");
        }

        await bed.RestartAsync();
        await bed.RunAsync("Hallo.");

        Prompt(bed, 1).ShouldContain(ConversationSkillsTexts.OfferOpen);
    }

    [Test]
    public async Task Pasted_text_takes_them_away_for_this_run_and_the_next()
    {
        await using var bed = await StartAsync(On);

        var first = await bed.RunSegmentsAsync([OrchestrationTestBed.Speech("Lies das."), OrchestrationTestBed.Pasted("Eine Mail")]);
        await bed.RunAsync("Danke.", first.GetProperty("id").GetGuid());

        HasSkills(bed, 0).ShouldBeFalse();
        HasSkills(bed, 1).ShouldBeFalse();
    }

    [Test]
    public async Task A_tool_result_leaves_them_in_its_own_run_and_takes_them_from_the_next()
    {
        await using var bed = await StartAsync(On, connectPeer: true);
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(OrchestrationTestBed.Key(FakeAppPeer.ListTool), new { filter = "a" }));

        var first = await bed.RunAsync("Was ist da?");
        await bed.RunAsync("Danke.", first.GetProperty("id").GetGuid());

        bed.Llm.Requests.Count.ShouldBe(3);
        Enumerable.Range(0, 3).Select(index => HasSkills(bed, index)).ShouldBe([true, true, false]);
    }

    [TestCase(MemoryItemOrigin.PastedByCommand, false)]
    [TestCase(MemoryItemOrigin.OwnerCommand, true)]
    public async Task A_recalled_item_of_pasted_origin_takes_them_away(MemoryItemOrigin origin, bool expected)
    {
        await using var bed = await StartAsync(On);
        await RememberAsync(origin);

        await bed.RunAsync("Hallo.");

        HasSkills(bed, 0).ShouldBe(expected);
    }

    private static async Task<OrchestrationTestBed> StartAsync(
        IReadOnlyDictionary<string, string?>? settings, string? language = UiLanguages.De, bool connectPeer = false,
        Action<IServiceCollection>? services = null)
    {
        var bed = await OrchestrationTestBed.StartAsync(settings, connectPeer, services: services);
        if (language is not null)
        {
            (await bed.Client.PutAsJsonAsync("/" + PreferenceRoutes.Language, new { language })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        }

        return bed;
    }

    private static async Task RememberAsync(MemoryItemOrigin origin)
    {
        var now = DateTime.UtcNow;
        await using var context = TestDatabase.CreateContext();
        context.Add(new MemoryItem
        {
            Id = Guid.NewGuid(), OwnerId = SingleOwnerId.OwnerId, Kind = MemoryKind.Rule, Text = "Keep answers short.", OriginQuote = "Original",
            Keywords = [], Origin = origin, Status = MemoryItemStatus.Active, CreatedUtc = now, ChangedUtc = now,
            ReviewUtc = now.AddDays(MemoryLimits.ReviewAfterDays),
        });
        await context.SaveChangesAsync();
    }

    private static string Prompt(OrchestrationTestBed bed, int request) => bed.Llm.Requests[request].SystemPrompt;

    private static bool HasSkills(OrchestrationTestBed bed, int request) =>
        Prompt(bed, request).Contains(ConversationSkillsTexts.Heading, StringComparison.Ordinal);
}
