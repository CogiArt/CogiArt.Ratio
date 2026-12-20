// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Klacks.Regista.Api.Infrastructure.Llm;
using Klacks.Regista.Tests.Integration;
using Shouldly;

namespace Klacks.Regista.Tests.Api;

/// <summary>
/// The owner's first steps work through every guard at once (Regista's request guard header, the library's Origin rule and the owner
/// cookie): the first-start setup opens a session, the owner then reads the preferences, the empty list of connections to other apps and
/// the LLM tasks orchestration and summary; after sign-out the routes refuse again and the password signs in once more. Runs only in
/// <c>regista_test</c>.
/// </summary>
[TestFixture]
public class OwnerSignInTests
{
    private const string OwnerPassword = "integration-owner-password-4c1e";
    private const string SetupPath = "/api/session/setup";
    private const string LoginPath = "/api/session/login";
    private const string LogoutPath = "/api/session/logout";
    private const string PreferencesPath = "/api/preferences";
    private const string ConnectionsPath = "/api/mcp-client/connections";
    private const string TasksPath = "/api/llm/tasks";
    private const string TaskKeyProperty = "taskKey";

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
    public async Task The_setup_signs_the_owner_in_and_the_owner_reads_the_settings()
    {
        var client = _factory!.CreateGuardedClient();

        (await client.PostAsJsonAsync(SetupPath, new { password = OwnerPassword })).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await client.GetAsync(PreferencesPath)).StatusCode.ShouldBe(HttpStatusCode.OK);
        var connections = await client.GetAsync(ConnectionsPath);
        connections.StatusCode.ShouldBe(HttpStatusCode.OK);
        JsonDocument.Parse(await connections.Content.ReadAsStringAsync()).RootElement.GetArrayLength().ShouldBe(0);
        var tasks = JsonDocument.Parse(await client.GetStringAsync(TasksPath)).RootElement.EnumerateArray()
            .Select(task => task.GetProperty(TaskKeyProperty).GetString())
            .ToList();
        tasks.ShouldBe(
            [RegistaLlmTasks.Orchestration, RegistaLlmTasks.Summary, RegistaLlmTasks.MemoryPass, RegistaLlmTasks.SpeechPostProcess],
            ignoreOrder: true);
    }

    [Test]
    public async Task After_sign_out_the_routes_refuse_and_the_password_signs_in_again()
    {
        var client = _factory!.CreateGuardedClient();
        (await client.PostAsJsonAsync(SetupPath, new { password = OwnerPassword })).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await client.PostAsync(LogoutPath, null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await client.GetAsync(PreferencesPath)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        (await client.PostAsJsonAsync(LoginPath, new { password = OwnerPassword })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await client.GetAsync(PreferencesPath)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }
}
