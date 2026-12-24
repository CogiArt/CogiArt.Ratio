// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using CogiArt.Common.Api.AppLink.SignIn.Linked;
using CogiArt.Common.Api.Auth.Sessions;
using CogiArt.Ratio.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace CogiArt.Ratio.Tests.Api;

/// <summary>
/// The shared sign-in of CogiArt.Common as Ratio maps it: start and finish are anonymous, so the request guard is what keeps a foreign
/// page from them, and without a link no attempt is opened. An install that is not paired keeps its own password.
/// </summary>
[TestFixture]
public class SignInLinkedApiTests
{
    private const string StartPath = "/api/app-link/sign-in/start";
    private const string FreshStartPath = "/api/app-link/sign-in/fresh/start";
    private const string FinishPath = "/api/app-link/sign-in/finish";
    private const string SourcePath = "/api/app-link/sign-in/source";
    private const string SessionPath = "/api/session";
    private const string FetchSiteHeader = "Sec-Fetch-Site";
    private const string CrossSite = "cross-site";
    private const string SetCookieHeader = "Set-Cookie";

    private RatioApiFactory _factory = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _factory = new RatioApiFactory();
    }

    [TearDown]
    public void TearDown() => _factory.Dispose();

    [TestCase(StartPath)]
    [TestCase(FinishPath)]
    [TestCase(FreshStartPath)]
    public async Task Without_the_request_header_the_call_is_refused_also_without_a_session(string path)
    {
        using var client = _factory.CreateClient();

        var response = await client.PostAsJsonAsync(path, new { });

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [TestCase(StartPath)]
    [TestCase(FinishPath)]
    [TestCase(FreshStartPath)]
    public async Task A_cross_site_call_is_refused(string path)
    {
        using var client = _factory.CreateGuardedClient();
        client.DefaultRequestHeaders.Add(FetchSiteHeader, CrossSite);

        var response = await client.PostAsJsonAsync(path, new { });

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task Without_a_link_start_opens_nothing_and_never_answers_401()
    {
        using var client = _factory.CreateGuardedClient();

        var response = await client.PostAsync(StartPath, null);

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        response.Headers.Contains(SetCookieHeader).ShouldBeFalse();
        (await response.Content.ReadAsStringAsync()).ShouldContain("not-linked");
    }

    [Test]
    public async Task The_start_of_a_proof_answers_401_without_a_session_and_opens_nothing()
    {
        using var client = _factory.CreateGuardedClient();

        var response = await client.PostAsync(FreshStartPath, null);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        response.Headers.Contains(SetCookieHeader).ShouldBeFalse();
        (await response.Content.ReadAsStringAsync()).ShouldBeEmpty();
        await using var context = TestDatabase.CreateContext();
        (await context.Set<OwnerSession>().AnyAsync()).ShouldBeFalse();
        (await context.Set<SignInDerivedSession>().AnyAsync()).ShouldBeFalse();
    }

    [Test]
    public async Task An_install_that_is_not_paired_names_no_source_and_keeps_its_own_password()
    {
        using var client = _factory.CreateGuardedClient();

        (await client.GetStringAsync(SourcePath)).ShouldContain("\"name\":null");
        (await client.GetStringAsync(SessionPath)).ShouldNotContain("\"signInAtHouse\":true");
    }
}
