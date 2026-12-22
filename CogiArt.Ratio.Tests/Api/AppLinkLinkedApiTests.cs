// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CogiArt.Common.Api.AppLink;
using CogiArt.Common.Api.AppLink.Linked;
using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Llm;
using CogiArt.Ratio.Api.Presentation.Constants;
using CogiArt.Ratio.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace CogiArt.Ratio.Tests.Api;

/// <summary>
/// The linked side of AppLink on Ratio's real host. Connecting and applying need a fresh owner sign-in although Ratio's own route rule
/// ignores the endpoint kind (the library adds the demand itself): an old sign-in and a recovery session are refused. Once a source
/// manages the providers, Ratio's provider routes no longer store a key or change a shared provider; before that the owner enters
/// providers as before. No test reaches a source: the codes are invalid or no link is stored.
/// </summary>
[TestFixture]
[NonParallelizable]
public class AppLinkLinkedApiTests
{
    private const string OwnerPassword = "integration-owner-password-4c1e";
    private const string SetupPath = "/api/session/setup";
    private const string StepUpPath = "/api/session/step-up";
    private const string Source = "/" + AppLinkRoutes.Source;
    private const string Preview = "/" + AppLinkRoutes.SourcePreview;
    private const string Apply = "/" + AppLinkRoutes.SourceApply;
    private const string Refresh = "/" + AppLinkRoutes.SourceRefresh;
    private const string Providers = "/" + LlmRoutes.Providers;
    private const string SharedProviderId = "shared-test";
    private const string OwnProviderId = "own-test";
    private const string AgeSignIn = "UPDATE owner_session SET authenticated_utc = authenticated_utc - interval '1 hour'";
    private const string RestrictSession = "UPDATE owner_session SET recovery_restricted = TRUE";

    private RatioApiFactory? _factory;
    private HttpClient _client = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _factory = new RatioApiFactory();
        _client = _factory.CreateGuardedClient();
        (await _client.PostAsJsonAsync(SetupPath, new { password = OwnerPassword })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [TearDown]
    public async Task TearDown()
    {
        _client.Dispose();
        _factory?.Dispose();
        await TestDatabase.ResetAsync();
    }

    [Test]
    public async Task A_fresh_sign_in_passes_the_gate_of_connect_and_apply()
    {
        var connect = await ConnectAsync();
        var apply = await ApplyAsync();

        connect.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await TitleAsync(connect)).ShouldBe(AppLinkErrorTexts.CodeNotValidTitle);
        apply.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await TitleAsync(apply)).ShouldBe(AppLinkErrorTexts.NotConnectedTitle);
    }

    [Test]
    public async Task An_old_sign_in_is_refused_on_connect_and_apply_only()
    {
        await ExecuteAsync(AgeSignIn);

        foreach (var response in new[] { await ConnectAsync(), await ApplyAsync() })
        {
            response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
            response.Headers.GetValues(KcFreshSignIn.HeaderName).ShouldBe([KcFreshSignIn.HeaderValue]);
        }

        (await _client.GetAsync(Source)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task After_a_step_up_an_old_sign_in_passes_the_gate_again()
    {
        await ExecuteAsync(AgeSignIn);
        (await ConnectAsync()).StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        (await _client.PostAsJsonAsync(StepUpPath, new { password = OwnerPassword })).IsSuccessStatusCode.ShouldBeTrue();

        (await TitleAsync(await ConnectAsync())).ShouldBe(AppLinkErrorTexts.CodeNotValidTitle);
        (await TitleAsync(await ApplyAsync())).ShouldBe(AppLinkErrorTexts.NotConnectedTitle);
    }

    [Test]
    public async Task A_recovery_session_may_read_and_refresh_but_never_connect_apply_preview_or_disconnect()
    {
        await ExecuteAsync(RestrictSession);

        var stepUp = await _client.PostAsJsonAsync(StepUpPath, new { password = OwnerPassword });
        stepUp.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await ConnectAsync()).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await ApplyAsync()).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await _client.GetAsync(Preview)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await _client.DeleteAsync(Source)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await _client.GetAsync(Source)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await _client.PostAsync(Refresh, null)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task Without_a_session_every_link_route_is_unauthorized()
    {
        using var anonymous = _factory!.CreateGuardedClient();

        (await anonymous.GetAsync(Source)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await anonymous.GetAsync(Preview)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await anonymous.PostAsJsonAsync(Source, new { code = "x" })).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await anonymous.DeleteAsync(Source)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task A_write_without_the_request_guard_header_is_refused()
    {
        _client.DefaultRequestHeaders.Remove(RequestGuardHeaders.RequiredHeaderName);

        var response = await ConnectAsync();

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        response.Headers.Contains(KcFreshSignIn.HeaderName).ShouldBeFalse();
    }

    [Test]
    public async Task Unlinked_the_owner_enters_a_provider_with_a_key()
    {
        (await CreateKeyedProviderAsync()).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task Linked_no_new_key_is_stored_and_a_shared_provider_is_read_only()
    {
        (await CreateKeyedProviderAsync(SharedProviderId)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await using (var context = TestDatabase.CreateContext())
        {
            context.Add(new AppLinkSource { Id = AppLinkSource.SingleId, SourceName = "Test source", State = AppLinkLinkState.Active });
            await context.SaveChangesAsync();
        }

        await ExecuteAsync("UPDATE llm_provider_setting SET is_shared = TRUE WHERE provider_id = '" + SharedProviderId + "'");

        var create = await CreateKeyedProviderAsync();
        var change = await _client.PutAsJsonAsync(Providers + "/" + SharedProviderId, new { requiresApiKey = true, isEnabled = false, priority = 2 });
        var delete = await _client.DeleteAsync(Providers + "/" + SharedProviderId);

        foreach (var response in new[] { create, change, delete })
        {
            response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
            (await TitleAsync(response)).ShouldBe(LlmErrorTexts.ManagedElsewhereTitle);
        }
    }

    private Task<HttpResponseMessage> ConnectAsync() => _client.PostAsJsonAsync(Source, new { code = "not-a-code" });

    private Task<HttpResponseMessage> ApplyAsync() => _client.PostAsJsonAsync(Apply, new { contentTag = "none" });

    private Task<HttpResponseMessage> CreateKeyedProviderAsync(string providerId = OwnProviderId) =>
        _client.PostAsJsonAsync(Providers, new
        {
            providerId, providerName = providerId, apiKey = "not-a-real-key", requiresApiKey = true, baseUrl = "https://llm.example.com/v1/",
            isEnabled = true, priority = 1,
        });

    private static async Task ExecuteAsync(string sql)
    {
        await using var context = TestDatabase.CreateContext();
        await context.Database.ExecuteSqlRawAsync(sql);
    }

    private static async Task<string?> TitleAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("title").GetString();
}
