// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth;
using CogiArt.Ratio.Tests.Integration;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Ratio.Tests.Api;

/// <summary>
/// The routes a restricted session (recovery code or emergency link) is let through, the app's and the library's, as one list, so
/// none is added unnoticed; a change of CogiArt.Common shows here too. Closed to such a session is whatever creates or changes an
/// access or a key, or sends one to a freely chosen address. Inside the confirmation route such a session may only decline (<c>RestrictedSessionDecisionApiTests</c>).
/// </summary>
[TestFixture]
public class RestrictedSessionRouteGuardTests
{
    private static readonly string[] Open =
    [
        "GET api/app-link/source",
        "GET api/app-link/source/picture",
        "GET api/conversations",
        "GET api/llm/administration",
        "GET api/llm/models",
        "GET api/llm/models/sync-log",
        "GET api/llm/providers",
        "GET api/llm/tasks",
        "GET api/llm/usage/today",
        "GET api/mcp-client/audit",
        "GET api/mcp-client/connections",
        "GET api/mcp-client/connections/{connectionId:guid}/tools",
        "GET api/mcp-client/settings",
        "GET api/preferences",
        "GET api/readiness",
        "GET api/runs/current",
        "GET api/runs/{runId:guid}",
        "GET api/session/events/reset",
        "GET api/session/notices",
        "GET api/session/second-factor",
        "GET api/speech/glossary",
        "GET api/speech/settings",
        "GET api/speech/status",
        "GET api/speech/voice",
        "POST api/app-link/source/refresh",
        "POST api/llm/models",
        "POST api/llm/models/sync",
        "POST api/llm/providers/discover",
        "POST api/llm/providers/{providerId}/models/sync",
        "POST api/runs/{runId:guid}/confirmations/{pendingId:guid}",
        "POST api/session/events",
        "POST api/session/step-up",
        "POST api/speech/glossary",
        "POST api/speech/synthesize",
        "POST api/speech/transcribe",
        "PUT api/preferences/language",
        "PUT api/preferences/theme",
        "PUT api/speech/settings",
        "PUT api/speech/voice/spoken-replies",
    ];

    private static readonly string[] OpenButNotToAnEmergencyLink =
    [
        "POST api/llm/models",
        "POST api/llm/models/sync",
        "POST api/llm/providers/discover",
        "POST api/llm/providers/{providerId}/models/sync",
    ];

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
    public void Only_the_listed_routes_let_a_restricted_session_through() => Keys(Allowed()).ShouldBe(Open);

    [Test]
    public void Only_the_listed_ones_among_them_stay_closed_to_an_emergency_link() =>
        Keys(KcRecoveryRestriction.ClosedToEmergencyLink(Allowed())).ShouldBe(OpenButNotToAnEmergencyLink);

    private List<Endpoint> Allowed() =>
        _factory!.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .Where(endpoint => endpoint.Metadata.GetMetadata<KcRecoveryAllowedMetadata>() is not null)
            .ToList();

    private static List<string> Keys(IEnumerable<Endpoint> endpoints) =>
        endpoints.Select(KcRecoveryRestriction.RouteKey).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToList();
}
