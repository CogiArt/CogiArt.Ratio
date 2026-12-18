// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.Auth;
using Klacks.Regista.Api.Presentation.Constants;
using Klacks.Regista.Tests.Integration;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Klacks.Regista.Tests.Api;

/// <summary>
/// Every route below <c>/api</c> needs the owner's session, except the anonymous session routes of the Auth area (state, setup, sign-in,
/// sign-out) and the 404 fallback of unknown API paths, and every route that needs the session also carries the recovery gate (a session opened with a recovery code may only read).
/// A new route without either fails here.
/// </summary>
[TestFixture]
public class OwnerRouteGuardTests
{
    private const string ApiPrefix = "api/";
    private const string SessionPrefix = "api/session";

    private static readonly string[] AnonymousSessionRoutes =
    [
        "api/session",
        "api/session/setup/code",
        "api/session/setup",
        "api/session/login",
        "api/session/logout",
        "api/session/setup/authenticator",
    ];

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
    public void Every_api_route_outside_the_anonymous_session_routes_needs_authorization()
    {
        var unprotected = ApiEndpoints()
            .Where(endpoint => endpoint.Metadata.GetMetadata<IAuthorizeData>() is null
                || endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null)
            .Select(endpoint => endpoint.RoutePattern.RawText!.TrimStart('/'))
            .Where(route => !AnonymousSessionRoutes.Contains(route) && route != ApiPaths.FallbackPattern)
            .ToList();

        unprotected.ShouldBeEmpty();
    }

    [Test]
    public void The_anonymous_routes_are_only_session_routes()
    {
        AnonymousSessionRoutes.ShouldAllBe(route => route.StartsWith(SessionPrefix, StringComparison.Ordinal));
    }

    [Test]
    public void Every_owner_route_carries_the_recovery_gate()
    {
        KcRecoveryRestriction.Ungated(ApiEndpoints(), KcAuthOptions.DefaultSchemeName).ShouldBeEmpty();
    }

    private List<RouteEndpoint> ApiEndpoints() =>
        _factory!.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Where(endpoint => endpoint.RoutePattern.RawText?.TrimStart('/').StartsWith(ApiPrefix, StringComparison.OrdinalIgnoreCase) == true)
            .ToList();
}
