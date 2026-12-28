// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using CogiArt.Common.Api.AboutMe;
using CogiArt.Common.Api.Auth;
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
/// <c>GET api/conversations/{id}/about-me</c>: the owner's session alone reads it, nothing of it is kept, cached or logged, a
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

        var response = await bed.Client.GetAsync(PathOf(run));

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

        var body = JsonDocument.Parse(await bed.Client.GetStringAsync(PathOf(run))).RootElement;
        body.GetProperty("callName").GetString().ShouldBe("Zzmira");
        body.GetProperty("homeTown").GetString().ShouldBe("Zzbeispielwil");
    }

    [Test]
    public async Task A_conversation_that_is_unknown_or_deleted_is_not_found()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        var run = await GettingToKnowAsync(bed);

        (await bed.Client.GetAsync(PathOf(Guid.NewGuid()))).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await bed.Client.DeleteAsync($"/api/conversations/{run}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await bed.Client.GetAsync(PathOf(run))).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task Without_the_owners_session_nothing_is_read_also_with_a_token()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        var run = await GettingToKnowAsync(bed);
        using var stranger = bed.Factory.CreateGuardedClient();
        stranger.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "not-a-token");

        (await stranger.GetAsync(PathOf(run))).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task It_is_authorized_exactly_as_deleting_a_conversation()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        var endpoints = bed.Factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>().ToList();

        var read = Rules(endpoints, "GET", RunRoutes.ConversationAboutMe);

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

        (await bed.Client.GetAsync(PathOf(run))).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task Nothing_of_the_answer_is_logged()
    {
        using var logs = new CapturingLoggerProvider();
        await using var bed = await OrchestrationTestBed.StartAsync(
            connectPeer: false, services: services => services.AddSingleton<ILoggerProvider>(logs));
        var run = await GettingToKnowAsync(bed);

        (await bed.Client.GetAsync(PathOf(run))).StatusCode.ShouldBe(HttpStatusCode.OK);

        logs.AllText.ShouldNotContain("Zzbeispielwil");
        logs.AllText.ShouldNotContain("Zzmira");
    }
}
