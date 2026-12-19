// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Mime;
using System.Text;
using Klacks.Regista.Api.Infrastructure.Persistence;
using Klacks.Regista.Api.Presentation.Constants;
using Klacks.Regista.Tests.Integration;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Shouldly;

namespace Klacks.Regista.Tests.Api;

/// <summary>
/// The anonymous health route for the installer and Atrium: GET and HEAD without a session or request header answer 200 <c>Healthy</c>
/// while the database answers, 503 <c>Unhealthy</c> otherwise, never with a description, never cached; a write is not answered with a
/// health result. Outside <c>/api</c> it is the only route of the API (the UI fallback exists only with a built UI). The database check
/// reports a refused connection as plain Unhealthy and reuses one answer for a short time.
/// </summary>
[TestFixture]
public class HealthEndpointTests
{
    private const string HealthyBody = "Healthy";
    private const string UnhealthyBody = "Unhealthy";
    private const string LeakedDetail = "detail-that-must-not-leak";
    private const string ApiPrefix = "api/";
    private const string HealthRoute = "health";
    private const string ClosedPortConnectionString =
        "Host=127.0.0.1;Port=9;Database=regista_closed;Username=nobody;Password=none;Timeout=2";

    [OneTimeSetUp]
    public Task OneTimeSetUp() => TestDatabase.ResetAsync();

    [Test]
    public async Task Get_and_head_without_a_session_answer_healthy_and_are_not_cached()
    {
        using var factory = new RegistaApiFactory();
        using var client = factory.CreateClient();

        var get = await client.GetAsync(HealthEndpoint.Path);
        var head = await client.SendAsync(new HttpRequestMessage(HttpMethod.Head, HealthEndpoint.Path));

        get.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await get.Content.ReadAsStringAsync()).ShouldBe(HealthyBody);
        get.Headers.CacheControl!.NoStore.ShouldBeTrue();
        head.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task A_failing_check_answers_503_with_one_word_and_no_detail()
    {
        using var factory = new RegistaApiFactory(services: collection =>
            collection.AddHealthChecks().AddCheck("failing", () => HealthCheckResult.Unhealthy(LeakedDetail, new InvalidOperationException(LeakedDetail))));
        using var client = factory.CreateClient();

        var response = await client.GetAsync(HealthEndpoint.Path);

        response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        (await response.Content.ReadAsStringAsync()).ShouldBe(UnhealthyBody);
    }

    [Test]
    public async Task A_write_to_the_route_gets_no_health_answer()
    {
        using var factory = new RegistaApiFactory();
        using var client = factory.CreateGuardedClient();

        var response = await client.PostAsync(HealthEndpoint.Path, new StringContent("{}", Encoding.UTF8, MediaTypeNames.Application.Json));

        response.StatusCode.ShouldNotBe(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).ShouldNotBe(HealthyBody);
    }

    [Test]
    public void The_health_route_is_the_only_route_outside_the_api()
    {
        using var factory = new RegistaApiFactory();

        var routes = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Select(endpoint => endpoint.RoutePattern.RawText?.TrimStart('/') ?? string.Empty)
            .Where(route => !route.StartsWith(ApiPrefix, StringComparison.OrdinalIgnoreCase))
            .Distinct()
            .ToList();

        routes.ShouldBe([HealthRoute]);
    }

    [Test]
    public async Task A_database_that_refuses_the_connection_is_plain_unhealthy()
    {
        var options = new DbContextOptionsBuilder<RegistaDbContext>().UseNpgsql(ClosedPortConnectionString).Options;
        await using var context = new RegistaDbContext(options);
        var check = new DatabaseHealthCheck(context, new DatabaseHealthCache(TimeProvider.System));

        var result = await check.CheckHealthAsync(new HealthCheckContext());

        result.Status.ShouldBe(HealthStatus.Unhealthy);
        result.Description.ShouldBeNull();
        result.Exception.ShouldBeNull();
    }

    [Test]
    public async Task The_cache_reuses_one_answer_while_it_is_fresh()
    {
        var clock = new SteppingClock(DateTimeOffset.UnixEpoch);
        var cache = new DatabaseHealthCache(clock);
        var probes = 0;
        Task<bool> Probe(CancellationToken _) => Task.FromResult(++probes == 1);

        (await cache.GetAsync(Probe, CancellationToken.None)).ShouldBeTrue();
        (await cache.GetAsync(Probe, CancellationToken.None)).ShouldBeTrue();
        probes.ShouldBe(1);

        clock.Now += TimeSpan.FromSeconds(DatabaseHealthCache.FreshForSeconds);
        (await cache.GetAsync(Probe, CancellationToken.None)).ShouldBeFalse();
        probes.ShouldBe(2);
    }

    private sealed class SteppingClock(DateTimeOffset start) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = start;

        public override DateTimeOffset GetUtcNow() => Now;
    }
}
