// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Klacks.Common.Api.Core;
using Klacks.Common.Api.Llm.Providers;
using Klacks.Regista.Api.Application.Orchestration;
using Klacks.Regista.Api.Presentation.Constants;
using Klacks.Regista.Tests.Api;
using Klacks.Regista.Tests.Integration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Net.Http.Headers;
using Shouldly;

namespace Klacks.Regista.Tests.Orchestration;

/// <summary>
/// One Regista test host with a scripted model in place of every provider, a signed-in owner and, on request, a connection "Pennino" to
/// a <see cref="FakeAppPeer"/> whose tools are accepted through the library's owner routes (read tools Allowed, the writing tool Confirm).
/// Runs only in <c>regista_test</c>.
/// </summary>
internal sealed class OrchestrationTestBed : IAsyncDisposable
{
    internal const string ConnectionKey = "pennino";
    internal const string ConnectionName = "Pennino";
    internal const string RunsPath = "/api/runs";
    private const string OwnerPassword = "orchestration-owner-password-7d2a";
    private const string SetupPath = "/api/session/setup";
    private const string LoginPath = "/api/session/login";
    private const string ConnectionsPath = "/api/mcp-client/connections";
    private const string AllowedPolicy = "Allowed";
    private const string ConfirmPolicy = "Confirm";

    private OrchestrationTestBed(RegistaApiFactory factory, HttpClient client, ScriptedLlm llm)
    {
        Factory = factory;
        Client = client;
        Llm = llm;
    }

    internal RegistaApiFactory Factory { get; }

    internal HttpClient Client { get; }

    internal ScriptedLlm Llm { get; }

    internal FakeAppPeer? Peer { get; private set; }

    internal static string Key(string tool) => ConnectionKey + "__" + tool;

    internal static async Task<OrchestrationTestBed> StartAsync(IReadOnlyDictionary<string, string?>? settings = null, bool connectPeer = true)
    {
        await TestDatabase.ResetAsync();
        var llm = new ScriptedLlm();
        var factory = new RegistaApiFactory(settings, services =>
        {
            services.RemoveAll<ILlmProviderFactory>();
            services.AddSingleton<ILlmProviderFactory>(llm);
        });
        var client = factory.CreateGuardedClient();
        (await client.PostAsJsonAsync(SetupPath, new { password = OwnerPassword })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var bed = new OrchestrationTestBed(factory, client, llm);
        if (connectPeer)
        {
            await bed.ConnectPeerAsync();
        }

        return bed;
    }

    internal async Task<JsonElement> RunAsync(string message, Guid? continueRunId = null)
    {
        var response = await Client.PostAsJsonAsync(RunsPath, new { message, continueRunId });
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.Clone();
    }

    /// <summary>A second client of the same owner, signed in with the password, that sends the page's Origin but not the guard header.</summary>
    internal async Task<HttpClient> SignedInClientWithoutGuardHeaderAsync()
    {
        var client = Factory.CreateClient();
        client.DefaultRequestHeaders.Add(HeaderNames.Origin, client.BaseAddress!.GetLeftPart(UriPartial.Authority));
        using var login = new HttpRequestMessage(HttpMethod.Post, LoginPath) { Content = JsonContent.Create(new { password = OwnerPassword }) };
        login.Headers.Add(RequestGuardHeaders.RequiredHeaderName, RequestGuardHeaders.RequiredHeaderValue);
        (await client.SendAsync(login)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        return client;
    }

    /// <summary>Holds the owner's work gate, as a run that is still working does.</summary>
    internal OwnerWorkLease HoldOwnerGate()
    {
        using var scope = Factory.Services.CreateScope();
        var ownerId = scope.ServiceProvider.GetRequiredService<ICurrentOwnerId>().Value;
        return Factory.Services.GetRequiredService<OrchestrationRunStore>().TryEnter(ownerId).ShouldNotBeNull();
    }

    internal Task<HttpResponseMessage> DecideAsync(Guid runId, Guid pendingId, string decision) =>
        Client.PostAsJsonAsync($"{RunsPath}/{runId}/confirmations/{pendingId}", new { decision });

    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        await Factory.DisposeAsync();
        if (Peer is not null)
        {
            await Peer.DisposeAsync();
        }
    }

    private async Task ConnectPeerAsync()
    {
        Peer = await FakeAppPeer.StartAsync();
        var added = await Client.PostAsJsonAsync(
            ConnectionsPath, new { key = ConnectionKey, name = ConnectionName, baseUrl = Peer.BaseUrl, token = FakeAppPeer.Token });
        added.StatusCode.ShouldBe(HttpStatusCode.Created, await added.Content.ReadAsStringAsync());
        var connectionId = JsonDocument.Parse(await added.Content.ReadAsStringAsync()).RootElement.GetProperty("id").GetGuid();
        var tools = JsonDocument.Parse(await Client.GetStringAsync($"{ConnectionsPath}/{connectionId}/tools")).RootElement;
        foreach (var tool in tools.EnumerateArray())
        {
            var policy = tool.GetProperty("name").GetString() == FakeAppPeer.CreateDraftTool ? ConfirmPolicy : AllowedPolicy;
            var set = await Client.PutAsJsonAsync(
                $"/api/mcp-client/tools/{tool.GetProperty("id").GetGuid()}/policy",
                new { policy, fingerprint = tool.GetProperty("seenFingerprint").GetString() });
            set.StatusCode.ShouldBe(HttpStatusCode.NoContent, await set.Content.ReadAsStringAsync());
        }
    }
}
