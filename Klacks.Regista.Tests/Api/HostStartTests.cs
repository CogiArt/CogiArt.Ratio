// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Klacks.Regista.Tests.Integration;
using Shouldly;

namespace Klacks.Regista.Tests.Api;

/// <summary>
/// The host starts against the migrated test database and answers its session route <c>GET api/session</c> (anonymous, the Auth
/// area's session state; the health route is <c>/health</c>, <c>HealthEndpointTests</c>): with no owner yet it asks for the setup.
/// Owner routes refuse a caller without a session, and a write without the request guard header is refused before it reaches any route.
/// </summary>
[TestFixture]
public class HostStartTests
{
    private const string SessionPath = "/api/session";
    private const string PreferencesPath = "/api/preferences";
    private const string ConnectionsPath = "/api/mcp-client/connections";
    private const string LlmProvidersPath = "/api/llm/providers";
    private const string StateProperty = "state";
    private const string SetupRequired = "SetupRequired";

    private RegistaApiFactory? _factory;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _factory = new RegistaApiFactory();
    }

    [TearDown]
    public void TearDown() => _factory?.Dispose();

    [Test]
    public async Task The_session_route_answers_and_asks_for_the_owner_setup()
    {
        var response = await _factory!.CreateClient().GetAsync(SessionPath);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var state = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        state.GetProperty(StateProperty).GetString().ShouldBe(SetupRequired);
    }

    [TestCase(PreferencesPath)]
    [TestCase(ConnectionsPath)]
    [TestCase(LlmProvidersPath)]
    public async Task An_owner_route_refuses_a_caller_without_a_session(string path)
    {
        var response = await _factory!.CreateGuardedClient().GetAsync(path);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task A_write_without_the_request_guard_header_is_refused()
    {
        var response = await _factory!.CreateClient().PostAsJsonAsync(ConnectionsPath, new { });

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }
}
