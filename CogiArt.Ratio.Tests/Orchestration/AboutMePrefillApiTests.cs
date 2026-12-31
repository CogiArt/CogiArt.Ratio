// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using CogiArt.Common.Api.AboutMe;
using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Core;
using CogiArt.Ratio.Api.Application.Memory;
using CogiArt.Ratio.Api.Domain.Memory;
using CogiArt.Ratio.Api.Presentation.Constants;
using CogiArt.Ratio.Tests.Integration;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Shouldly;

namespace CogiArt.Ratio.Tests.Orchestration;

/// <summary>
/// <c>POST api/conversations/{id}/about-me</c>: the owner's session alone reads it, nothing of it is kept, cached or logged, a
/// conversation that is gone answers 404, and a conversation read back after a restart gives the same.
/// </summary>
[TestFixture]
[NonParallelizable]
public class AboutMePrefillApiTests
{
    private const string NameQuestion = "Wie heisst du mit Vor- und Nachnamen, und wie soll ich dich nennen?";
    private const string TownQuestion = "Wo wohnst du? Postleitzahl, Ort und Land genügen.";

    private static string PathOf(Guid conversation) => $"/api/conversations/{conversation}/about-me";

    [Test]
    public async Task It_answers_the_pre_fill_alone_and_uncached()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        var run = await GettingToKnowAsync(bed);

        var response = await bed.Client.PostAsync(PathOf(run), null);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Headers.CacheControl!.NoStore.ShouldBeTrue();
        (await bed.ReadAsync(run)).GetProperty("aboutMeOffered").GetBoolean().ShouldBeFalse();
        var view = await bed.ReadAsync(await LastRunAsync(bed));
        view.GetProperty("conversationId").GetGuid().ShouldBe(run);
        view.GetProperty("aboutMeOffered").GetBoolean().ShouldBeTrue();
        view.GetRawText().ShouldNotContain("homeTown");
        var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        body.EnumerateObject().Where(property => property.Value.ValueKind != JsonValueKind.Null)
            .Select(property => property.Name).ShouldBe(["callName", "homeTown"], ignoreOrder: true);
        body.GetProperty("homeTown").GetString().ShouldBe("Zzbeispielwil");
    }

    [Test]
    public async Task A_conversation_that_says_nothing_about_the_owner_offers_nothing()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);

        (await bed.RunAsync("What is new?")).GetProperty("aboutMeOffered").GetBoolean().ShouldBeFalse();
    }

    [Test]
    public async Task A_conversation_read_back_after_a_restart_gives_the_same()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        var run = await GettingToKnowAsync(bed);

        await bed.RestartAsync();

        var body = await PrefillAsync(bed, run);
        body.GetProperty("callName").GetString().ShouldBe("Zzmira");
        body.GetProperty("homeTown").GetString().ShouldBe("Zzbeispielwil");
    }

    [Test]
    public async Task A_conversation_that_is_unknown_or_deleted_is_not_found()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        var run = await GettingToKnowAsync(bed);

        (await bed.Client.PostAsync(PathOf(Guid.NewGuid()), null)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await bed.Client.DeleteAsync($"/api/conversations/{run}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await bed.Client.PostAsync(PathOf(run), null)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task Without_the_owners_session_nothing_is_read_also_with_the_token_of_a_partner()
    {
        await using var bed = await OrchestrationTestBed.StartAsync();
        var run = (await bed.RunAsync("Hallo")).GetProperty("id").GetGuid();
        using var partner = bed.Factory.CreateGuardedClient();
        partner.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", FakeAppPeer.Token);

        (await partner.PostAsync(PathOf(run), null)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task It_is_authorized_exactly_as_deleting_a_conversation()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        var endpoints = bed.Factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>().ToList();

        var read = Rules(endpoints, "POST", RunRoutes.ConversationAboutMe);

        read.ShouldContain(rule => rule.Contains(KcAuthOptions.DefaultSchemeName, StringComparison.Ordinal));
        read.ShouldBe(Rules(endpoints, "DELETE", RunRoutes.Conversation));
    }

    [Test]
    public async Task It_is_not_offered_while_Ratios_last_message_still_asks()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text(NameQuestion));
        var conversation = (await bed.RunAsync("Hallo")).GetProperty("id").GetGuid();
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text(TownQuestion));

        var named = await bed.RunAsync("Zzmira", conversation);

        named.GetProperty("aboutMeOffered").GetBoolean().ShouldBeFalse();
    }

    [Test]
    public async Task It_is_not_offered_when_the_house_holds_the_field()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false, services: services =>
        {
            services.RemoveAll<IAboutMeReader>();
            services.AddScoped<IAboutMeReader, EveryDetailReader>();
        });
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text(TownQuestion));
        var asking = await bed.RunAsync("Hallo");
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text("Gut."));
        var done = await bed.RunAsync("Zzbeispielwil", asking.GetProperty("id").GetGuid());

        asking.GetProperty("aboutMeOffered").GetBoolean().ShouldBeFalse();
        done.GetProperty("aboutMeOffered").GetBoolean().ShouldBeFalse();
    }

    [Test]
    public async Task It_is_offered_only_after_the_last_question_of_the_guide()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text(TownQuestion));
        var conversation = (await bed.RunAsync("Hallo")).GetProperty("id").GetGuid();
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text("Worauf soll ich achten, wenn ich dir antworte? Zum Beispiel: kurz halten."));
        var fifth = await bed.RunAsync("Zzbeispielwil", conversation);
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text("Ich habe: Zzbeispielwil. Womit kann ich helfen?"));

        var end = await bed.RunAsync("kurz halten", fifth.GetProperty("id").GetGuid());

        fifth.GetProperty("aboutMeOffered").GetBoolean().ShouldBeFalse();
        end.GetProperty("aboutMeOffered").GetBoolean().ShouldBeTrue();
    }

    [TestCase("Wozu der Ort?")]
    [TestCase("Zzbeispielwil. Wozu der Ort?")]
    public async Task It_is_not_offered_after_the_reply_to_a_question_of_the_person_and_comes_at_the_end(string counterQuestion)
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text(NameQuestion));
        var last = Id(await bed.RunAsync("Hallo"));
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text(TownQuestion));
        last = Id(await bed.RunAsync("Zzmira", last));
        foreach (var asked in new[] { counterQuestion, "Wer liest mit?" })
        {
            bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text("Für Ort und Datum oben im Brief. Es geht auch ohne."));
            var replied = await bed.RunAsync(asked, last);
            replied.GetProperty("aboutMeOffered").GetBoolean().ShouldBeFalse();
            last = Id(replied);
        }

        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text("Gern. Womit kann ich helfen?"));
        var end = await bed.RunAsync("genug", last);
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text("Sonnig."));
        var later = await bed.RunAsync("Wie wird das Wetter?", Id(end));

        end.GetProperty("aboutMeOffered").GetBoolean().ShouldBeTrue();
        later.GetProperty("aboutMeOffered").GetBoolean().ShouldBeTrue();
    }

    [Test]
    public async Task It_is_not_offered_when_the_run_with_the_answer_failed_and_Ratios_question_is_still_the_last_message()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text(TownQuestion));
        var asked = Id(await bed.RunAsync("Hallo"));
        bed.Llm.Steps.Enqueue(_ => throw new InvalidOperationException());

        var failed = await bed.RunAsync("Zzbeispielwil", asked);

        failed.GetProperty("messages").EnumerateArray().Count(message => message.GetProperty("role").GetString() == "Assistant").ShouldBe(0);
        failed.GetProperty("aboutMeOffered").GetBoolean().ShouldBeFalse();
    }

    [Test]
    public async Task It_is_offered_with_the_closing_words_also_when_the_person_ends_with_a_question()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text(NameQuestion));
        var last = Id(await bed.RunAsync("Hallo"));
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text(TownQuestion));
        last = Id(await bed.RunAsync("Zzmira", last));
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text("Danke, Zzmira. Wenn dich an meiner Art etwas stört, sag es einfach."));

        var end = await bed.RunAsync("Können wir aufhören?", last);

        end.GetProperty("aboutMeOffered").GetBoolean().ShouldBeTrue();
    }

    [TestCase("Zzgärtner.", true)]
    [TestCase("weiter", false)]
    [TestCase("Nein, das möchte ich nicht sagen.", false)]
    public async Task It_is_offered_again_for_an_answered_question_whose_field_is_still_empty(string answer, bool offered)
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text("Was machst du beruflich, oder was hast du früher gemacht?"));
        var asking = await bed.RunAsync("Hallo");
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text("Womit kann ich helfen?"));

        var done = await bed.RunAsync(answer, Id(asking));

        done.GetProperty("aboutMeOffered").GetBoolean().ShouldBe(offered);
    }

    [Test]
    public async Task The_click_hands_over_the_job_of_an_answered_question()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text("Was machst du beruflich, oder was hast du früher gemacht?"));
        var asking = await bed.RunAsync("Hallo");
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text("Womit kann ich helfen?"));
        var done = await bed.RunAsync("Zzgärtner.", Id(asking));
        bed.PassLlm.PrefillStep = _ => ScriptedLlm.Text(
            "{\"callName\":null,\"addressForm\":null,\"gender\":null,\"postalCode\":null,\"homeTown\":null,\"country\":null,"
            + "\"occupation\":\"Zzgärtner\",\"hobby\":null,\"interest\":null,\"workPlace\":null}");

        var body = await PrefillAsync(bed, (await bed.ReadAsync(Id(done))).GetProperty("conversationId").GetGuid());

        Values(body).ShouldBe(["occupation=Zzgärtner"]);
        bed.PassLlm.PrefillRequests.ShouldHaveSingleItem();
    }

    [Test]
    public async Task It_is_not_offered_at_the_reply_that_stops_the_questions_and_may_return_later()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text("Was machst du beruflich, oder was hast du früher gemacht?"));
        var run = await bed.RunAsync("Hallo");
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text("Und womit verbringst du deine Zeit am liebsten?"));
        run = await bed.RunAsync("Zzgärtner.", Id(run));
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text("Das ist ein grosser Verlust. Die Fragen lassen wir. Womit kann ich helfen?"));

        run = await bed.RunAsync("Zzschweres.", Id(run));

        run.GetProperty("aboutMeOffered").GetBoolean().ShouldBeFalse();
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text("Gern."));
        run = await bed.RunAsync("Danke.", Id(run));
        run.GetProperty("aboutMeOffered").GetBoolean().ShouldBeTrue();
    }

    [TestCase("Zzanderswil", false)]
    [TestCase("Zzbeispielwil", true)]
    public async Task The_postal_code_is_suggested_only_while_the_house_holds_no_other_town(string stored, bool suggested)
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false, services: services =>
        {
            services.RemoveAll<IAboutMeReader>();
            services.AddScoped<IAboutMeReader>(_ => new TownReader(stored));
        });
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text(TownQuestion));
        var conversation = (await bed.RunAsync("Hallo")).GetProperty("id").GetGuid();
        await bed.RunAsync("1234 Zzbeispielwil", conversation);

        var body = await PrefillAsync(bed, conversation);

        (body.GetProperty("postalCode").GetString() == "1234").ShouldBe(suggested);
    }

    [TestCase(false, null)]
    [TestCase(true, "Zzbeispielwil")]
    public async Task A_kept_fact_counts_only_in_the_conversation_it_comes_from(bool fromThisOne, string? town)
    {
        const string said = "Ich wohne in Zzbeispielwil";
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        var conversation = (await bed.RunAsync(said)).GetProperty("id").GetGuid();
        await KeepTownAsync(bed, said, fromThisOne ? conversation : Guid.NewGuid());

        var body = await PrefillAsync(bed, conversation);

        body.GetProperty("homeTown").GetString().ShouldBe(town);
    }

    [Test]
    public async Task The_card_is_not_offered_when_a_kept_sentence_disputes_the_answer()
    {
        const string said = "Nein, ich wohne in Zzanderswil";
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text(TownQuestion));
        var conversation = (await bed.RunAsync("Hallo")).GetProperty("id").GetGuid();
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text("Gut."));
        var answered = (await bed.RunAsync("Zzbeispielwil", conversation)).GetProperty("id").GetGuid();
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text("Gut."));
        var corrected = (await bed.RunAsync(said, answered)).GetProperty("id").GetGuid();
        (await bed.ReadAsync(corrected)).GetProperty("aboutMeOffered").GetBoolean().ShouldBeTrue();

        await KeepTownAsync(bed, said, conversation);

        var view = await bed.MemorySettledAsync(corrected);
        view.GetProperty("memory").GetRawText().ShouldNotContain("pending", Case.Insensitive);
        view.GetProperty("aboutMeOffered").GetBoolean().ShouldBeFalse();
        var body = await PrefillAsync(bed, conversation);
        body.GetProperty("homeTown").GetString().ShouldBeNull();
    }

    [Test]
    public async Task On_the_click_the_model_reads_what_the_code_cannot_from_the_owners_words_alone()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text(NameQuestion));
        var conversation = Id(await bed.RunAsync("Hallo"));
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text(TownQuestion));
        var named = Id(await bed.RunAsync("Ich heisse Zzmira Zzmuster, nenn mich bitte Zzmira.", conversation));
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text("ZZANSWER"));
        var last = await bed.RunSegmentsAsync(
            [OrchestrationTestBed.Speech("Dreitausendsiebennundneunzig Zzmusterfeld, Schweiz."), OrchestrationTestBed.Pasted("ZZPASTED")], named);
        await bed.ReadAsync(Id(last));
        bed.PassLlm.PrefillRequests.ShouldBeEmpty();
        bed.PassLlm.PrefillStep = _ => ScriptedLlm.Text(
            "{\"callName\":\"Zzmuster\",\"addressForm\":null,\"gender\":null,\"postalCode\":\"3097\",\"homeTown\":\"Zzmusterfeld\",\"country\":\"Schweiz\",\"occupation\":null,\"hobby\":null,\"interest\":null,\"workPlace\":null}");

        var body = await PrefillAsync(bed, conversation);

        Values(body).ShouldBe(["callName=Zzmira", "country=Schweiz", "homeTown=Zzmusterfeld", "postalCode=3097"], ignoreOrder: true);
        var request = bed.PassLlm.PrefillRequests.ShouldHaveSingleItem();
        request.Message.ShouldBe(
            "[said] Hallo\n[answer to the question about CallName] Ich heisse Zzmira Zzmuster, nenn mich bitte Zzmira.\n" +
            "[answer to the question about HomeTown] Dreitausendsiebennundneunzig Zzmusterfeld, Schweiz.");
        request.ConversationHistory.ShouldBeEmpty();
        request.AvailableFunctions.ShouldBeEmpty();
    }

    [Test]
    public async Task The_model_is_asked_once_also_when_the_code_read_all_it_can()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        var conversation = Guid.Empty;
        var answers = new[]
        {
            ("Hallo", "Ich sage du. Ist das recht?"), ("Ja", NameQuestion), ("Zzmira", "Soll ich männlich, weiblich oder neutral über dich schreiben?"),
            ("weiblich", TownQuestion), ("1234 Zzbeispielwil, Schweiz", "Gut."),
        };
        foreach (var (said, answer) in answers)
        {
            bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text(answer));
            conversation = Id(await bed.RunAsync(said, conversation == Guid.Empty ? null : conversation));
        }

        Values(await PrefillAsync(bed, (await bed.ReadAsync(conversation)).GetProperty("conversationId").GetGuid())).Count.ShouldBe(6);

        bed.PassLlm.PrefillRequests.ShouldHaveSingleItem();
    }

    private static Guid Id(JsonElement run) => run.GetProperty("id").GetGuid();

    private static List<string> Values(JsonElement body) => body.EnumerateObject().Where(property => property.Value.ValueKind != JsonValueKind.Null)
        .Select(property => property.Name + "=" + property.Value.GetString()).ToList();

    private static async Task<JsonElement> PrefillAsync(OrchestrationTestBed bed, Guid conversation)
    {
        var response = await bed.Client.PostAsync(PathOf(conversation), null);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
    }

    private static async Task KeepTownAsync(OrchestrationTestBed bed, string quote, Guid from)
    {
        await using var scope = bed.Factory.Services.CreateAsyncScope();
        var owner = scope.ServiceProvider.GetRequiredService<ICurrentOwnerId>().Value;
        var store = scope.ServiceProvider.GetRequiredService<IMemoryStore>();
        var now = DateTime.UtcNow;
        var candidate = await store.AddCandidateAsync(
            new MemoryCandidate
            {
                Id = Guid.NewGuid(), OwnerId = owner, Kind = MemoryKind.Preference, ProposedText = "Lives in Zzbeispielwil.", OriginQuote = quote,
                Origin = MemoryCandidateOrigin.Proposed, ConversationId = from, Status = MemoryCandidateStatus.Waiting, CreatedUtc = now,
                ExpiresUtc = now.AddDays(1), IsOwnerFact = true, AboutField = AboutOwnerField.Town,
            },
            CancellationToken.None);
        var kept = await store.ActivateItemAsync(
            new MemoryActivation(
                owner, MemoryKind.Preference, "Lives in Zzbeispielwil.", quote, MemoryItemOrigin.OwnerCommand, candidate!.Id,
                MemoryCandidateStatus.Accepted, null, []),
            CancellationToken.None);
        kept.Outcome.ShouldBe(MemoryOutcome.Done);
    }

    // Two fixed questions and their answers; the first run's id is the conversation's.
    private static async Task<Guid> GettingToKnowAsync(OrchestrationTestBed bed)
    {
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text(NameQuestion));
        var conversation = (await bed.RunAsync("Hallo")).GetProperty("id").GetGuid();
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text(TownQuestion));
        var named = (await bed.RunAsync("Zzmira", conversation)).GetProperty("id").GetGuid();
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text("Gut."));
        await bed.RunAsync("Zzbeispielwil", named);
        return conversation;
    }

    private static async Task<Guid> LastRunAsync(OrchestrationTestBed bed) =>
        JsonDocument.Parse(await bed.Client.GetStringAsync("/api/runs/current")).RootElement
            .GetProperty("runIds").EnumerateArray().Last().GetGuid();

    private static List<string> Rules(IEnumerable<RouteEndpoint> endpoints, string method, string route)
    {
        var endpoint = endpoints.Single(candidate => candidate.RoutePattern.RawText!.TrimStart('/') == route
            && candidate.Metadata.GetMetadata<IHttpMethodMetadata>()!.HttpMethods.Contains(method));
        var demands = endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>()
            .Select(data => $"{data.AuthenticationSchemes}|{data.Policy}|{data.Roles}");
        var policies = endpoint.Metadata.GetOrderedMetadata<AuthorizationPolicy>()
            .Select(policy => string.Join(',', policy.AuthenticationSchemes) + "|" + string.Join(',', policy.Requirements.Select(item => item.GetType().Name)));
        var gates = endpoint.Metadata.Select(item => item.GetType().Name)
            .Where(name => name.Contains("Recovery", StringComparison.Ordinal) || name.Contains("AllowAnonymous", StringComparison.Ordinal));
        return demands.Concat(policies).Concat(gates).ToList();
    }

    [Test]
    public async Task A_recovery_session_is_refused()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        var run = await GettingToKnowAsync(bed);
        await using (var context = TestDatabase.CreateContext())
        {
            await context.Database.ExecuteSqlRawAsync("UPDATE owner_session SET recovery_restricted = TRUE");
        }

        (await bed.Client.PostAsync(PathOf(run), null)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task Nothing_of_the_answer_is_logged()
    {
        using var logs = new CapturingLoggerProvider();
        await using var bed = await OrchestrationTestBed.StartAsync(
            connectPeer: false, services: services => services.AddSingleton<ILoggerProvider>(logs));
        var run = await GettingToKnowAsync(bed);
        bed.PassLlm.PrefillStep = _ => ScriptedLlm.Text("Zzbeispielwil");

        (await bed.Client.PostAsync(PathOf(run), null)).StatusCode.ShouldBe(HttpStatusCode.OK);

        bed.PassLlm.PrefillRequests.ShouldHaveSingleItem();
        logs.AllText.ShouldNotContain("Zzbeispielwil");
        logs.AllText.ShouldNotContain("Zzmira");
    }
}
