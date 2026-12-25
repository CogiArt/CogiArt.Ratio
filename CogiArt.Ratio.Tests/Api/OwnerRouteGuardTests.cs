// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Hosting;
using CogiArt.Ratio.Api.Presentation.Constants;
using CogiArt.Ratio.Tests.Integration;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Ratio.Tests.Api;

/// <summary>
/// Every route below <c>/api</c> needs the owner's session, except the anonymous session routes of the Auth area (state, setup, sign-in,
/// sign-out), the identity ping of the desktop shell (this
/// computer only, checked by the library), the routes of the shared sign-in at the house, which open the session (the start of a proof asks for the session itself and answers 401 without one, <c>SignInLinkedApiTests</c>), and the 404 fallback of unknown API paths, and every route that needs the session also carries the recovery gate (a session opened with a recovery code may only read, and decline a waiting confirmation).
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

    private static readonly string[] AnonymousShellRoutes = [KcInstanceProofEndpoints.PingRoute];

    private static readonly string[] AnonymousHouseRoutes =
    [
        "api/app-link/sign-in/start",
        "api/app-link/sign-in/finish",
        "api/app-link/sign-in/source",
        "api/app-link/sign-in/apps",
        "api/app-link/sign-in/once",
        "api/app-link/sign-in/fresh/start",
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
    public void Every_api_route_outside_the_anonymous_session_routes_needs_authorization()
    {
        var unprotected = ApiEndpoints()
            .Where(endpoint => endpoint.Metadata.GetMetadata<IAuthorizeData>() is null
                || endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null)
            .Select(endpoint => endpoint.RoutePattern.RawText!.TrimStart('/'))
            .Where(route => !AnonymousSessionRoutes.Contains(route) && !AnonymousShellRoutes.Contains(route)
                && !AnonymousHouseRoutes.Contains(route) && route != ApiPaths.FallbackPattern)
            .ToList();

        unprotected.ShouldBeEmpty();
    }

    [Test]
    public void The_anonymous_routes_are_only_session_routes()
    {
        AnonymousSessionRoutes.ShouldAllBe(route => route.StartsWith(SessionPrefix, StringComparison.Ordinal));
    }

    [Test]
    public void The_identity_ping_of_the_shell_is_mapped()
    {
        ApiEndpoints().Select(endpoint => endpoint.RoutePattern.RawText!.TrimStart('/')).ShouldContain(KcInstanceProofEndpoints.PingRoute);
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
