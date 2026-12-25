// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CogiArt.Common.Api.Core.Notices;
using CogiArt.Ratio.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Ratio.Tests.Api;

/// <summary>Ratio takes the owner notices of the library: what they do in general is tested there.</summary>
[TestFixture]
public class OwnerNoticesApiTests
{
    private const string Route = "/api/session/notices";
    private const string SeenRoute = Route + "/seen";
    private const string SetupPath = "/api/session/setup";
    private const string Password = "a long test password";
    private const string Provider = "Example AI";
    private const string RestrictAllSessions = "UPDATE owner_session SET recovery_restricted = true";

    private RatioApiFactory _factory = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _factory = new RatioApiFactory();
    }

    [TearDown]
    public void TearDown() => _factory.Dispose();

    [Test]
    public async Task A_changed_ai_address_is_shown_until_the_owner_has_seen_it()
    {
        using var client = await SignedInClientAsync();
        await TellAsync();

        var notice = (await OpenAsync(client)).ShouldHaveSingleItem();
        notice.GetProperty("kind").GetString().ShouldBe(nameof(OwnerSecurityNoticeKind.AiAddressChanged));
        notice.GetProperty("name").GetString().ShouldBe(Provider);
        (await client.PostAsJsonAsync(SeenRoute, new { ids = new[] { notice.GetProperty("id").GetGuid() } }))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await OpenAsync(client)).ShouldBeEmpty();
    }

    [Test]
    public async Task A_recovery_session_reads_and_marks_nothing_and_a_stranger_does_neither()
    {
        using var client = await SignedInClientAsync();
        await TellAsync();
        await using (var context = TestDatabase.CreateContext())
        {
            await context.Database.ExecuteSqlRawAsync(RestrictAllSessions);
        }

        var id = (await OpenAsync(client)).ShouldHaveSingleItem().GetProperty("id").GetGuid();
        (await client.PostAsJsonAsync(SeenRoute, new { ids = new[] { id } })).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await OpenAsync(client)).Count.ShouldBe(1);

        using var stranger = _factory.CreateGuardedClient();
        (await stranger.GetAsync(Route)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    private async Task<HttpClient> SignedInClientAsync()
    {
        var client = _factory.CreateGuardedClient();
        (await client.PostAsJsonAsync(SetupPath, new { password = Password })).EnsureSuccessStatusCode();
        return client;
    }

    private static async Task<List<JsonElement>> OpenAsync(HttpClient client) =>
        [.. (await client.GetFromJsonAsync<JsonElement>(Route)).GetProperty("notices").EnumerateArray()];

    private async Task TellAsync()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        (await scope.ServiceProvider.GetRequiredService<OwnerSecurityNotifier>()
            .TellAsync(Guid.NewGuid(), OwnerSecurityNoticeKind.AiAddressChanged, Provider)).ShouldBeTrue();
    }
}
