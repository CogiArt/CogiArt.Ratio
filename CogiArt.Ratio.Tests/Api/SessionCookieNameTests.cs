// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using CogiArt.Ratio.Tests.Integration;
using Microsoft.AspNetCore.Mvc.Testing;
using Shouldly;

namespace CogiArt.Ratio.Tests.Api;

/// <summary>Ratio's session cookie has a name of its own, and a session under the earlier name goes on.</summary>
[TestFixture]
public class SessionCookieNameTests
{
    private const string Present = "cogiart_ratio_session";
    private const string Earlier = "owner_session";
    private const string OwnerPassword = "integration-owner-password-4c1e";
    private const string SetupPath = "/api/session/setup";
    private const string LogoutPath = "/api/session/logout";
    private const string PreferencesPath = "/api/preferences";
    private const string SetCookieHeader = "Set-Cookie";

    private RatioApiFactory? _factory;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _factory = new RatioApiFactory();
    }

    [TearDown]
    public void TearDown() => _factory?.Dispose();

    [Test]
    public async Task The_sign_in_sets_the_cookie_under_its_own_name()
    {
        var setCookie = await SignInAsync();

        setCookie.ShouldStartWith(Present + "=");
        setCookie.ShouldContain("httponly", Case.Insensitive);
        setCookie.ShouldContain("samesite=strict", Case.Insensitive);
    }

    [Test]
    public async Task A_session_under_the_earlier_name_goes_on_and_gets_the_present_name_with_the_same_end()
    {
        var setCookie = await SignInAsync();
        var value = ValueOf(setCookie);

        var response = await SendAsync(HttpMethod.Get, PreferencesPath, $"{Earlier}={value}");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var renamed = response.Headers.GetValues(SetCookieHeader).ShouldHaveSingleItem();
        renamed.ShouldStartWith($"{Present}={value};");
        renamed.ShouldContain("httponly", Case.Insensitive);
        renamed.ShouldContain("samesite=strict", Case.Insensitive);
        ExpiresOf(renamed).ShouldBe(ExpiresOf(setCookie));
    }

    [Test]
    public async Task With_the_present_cookie_nothing_is_set_and_the_earlier_one_is_not_read()
    {
        var value = ValueOf(await SignInAsync());

        var fine = await SendAsync(HttpMethod.Get, PreferencesPath, $"{Present}={value}; {Earlier}=other");
        var wrong = await SendAsync(HttpMethod.Get, PreferencesPath, $"{Present}=other; {Earlier}={value}");

        fine.StatusCode.ShouldBe(HttpStatusCode.OK);
        fine.Headers.Contains(SetCookieHeader).ShouldBeFalse();
        wrong.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task A_cookie_of_another_app_under_the_earlier_name_is_left_alone()
    {
        var response = await SendAsync(HttpMethod.Get, PreferencesPath, $"{Earlier}=of-another-app");

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        response.Headers.Contains(SetCookieHeader).ShouldBeFalse();
    }

    [Test]
    public async Task A_signed_out_session_does_not_come_back_under_the_earlier_name()
    {
        var value = ValueOf(await SignInAsync());
        (await SendAsync(HttpMethod.Post, LogoutPath, $"{Present}={value}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var response = await SendAsync(HttpMethod.Get, PreferencesPath, $"{Earlier}={value}");

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        SetCookies(response).ShouldNotContain(cookie => cookie.StartsWith($"{Present}={value}", StringComparison.Ordinal));
    }

    [Test]
    public async Task A_write_with_the_earlier_cookie_follows_the_same_origin_rule()
    {
        var value = ValueOf(await SignInAsync());
        using var client = _factory!.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        using var request = new HttpRequestMessage(HttpMethod.Put, PreferencesPath + "/theme") { Content = JsonContent.Create(new { theme = "dark" }) };
        request.Headers.Add("Cookie", $"{Earlier}={value}");
        request.Headers.Add("X-Ratio-Request", "1");

        (await client.SendAsync(request)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    private async Task<string> SignInAsync()
    {
        var response = await _factory!.CreateGuardedClient().PostAsJsonAsync(SetupPath, new { password = OwnerPassword });
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        return SetCookies(response).ShouldHaveSingleItem();
    }

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, string cookies)
    {
        using var client = _factory!.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        using var request = new HttpRequestMessage(method, path);
        request.Headers.Add("Cookie", cookies);
        request.Headers.Add("X-Ratio-Request", "1");
        request.Headers.Add("Origin", client.BaseAddress!.GetLeftPart(UriPartial.Authority));
        return await client.SendAsync(request);
    }

    private static List<string> SetCookies(HttpResponseMessage response) =>
        response.Headers.TryGetValues(SetCookieHeader, out var values) ? values.ToList() : [];

    private static string ValueOf(string setCookie) => setCookie[(setCookie.IndexOf('=') + 1)..setCookie.IndexOf(';')];

    private static string ExpiresOf(string setCookie) =>
        setCookie.Split("; ").Single(part => part.StartsWith("expires=", StringComparison.OrdinalIgnoreCase));
}
