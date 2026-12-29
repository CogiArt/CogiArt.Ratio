// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Llm.Providers;
using CogiArt.Common.Api.McpClient.Store;
using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Api.Presentation.Constants;
using CogiArt.Ratio.Tests.Api;
using CogiArt.Ratio.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Net.Http.Headers;
using Shouldly;

namespace CogiArt.Ratio.Tests.Orchestration;

/// <summary>
/// One Ratio test host with a scripted model in place of every provider, a signed-in owner and, on request, a connection "Dictor" to
/// a <see cref="FakeAppPeer"/> whose tools are accepted through the library's owner routes (read tools Allowed, the writing tools Confirm).
/// Runs work in the background: <see cref="RunAsync"/> and <see cref="DecideAndSettleAsync"/> poll the run as the UI does.
/// A test run sends its message as one speech segment; <see cref="RunSegmentsAsync"/> sends any segments.
/// Runs only in <c>ratio_test</c>.
/// </summary>
internal sealed class OrchestrationTestBed : IAsyncDisposable
{
    internal const string ConnectionKey = "dictor";
    internal const string ConnectionName = "Dictor";
    internal const string RunsPath = "/api/runs";
    private const string OwnerPassword = "orchestration-owner-password-7d2a";
    private const string SetupPath = "/api/session/setup";
    private const string LoginPath = "/api/session/login";
    private const string ConnectionsPath = "/api/mcp-client/connections";
    private const string AllowedPolicy = "Allowed";
    private const string ConfirmPolicy = "Confirm";
    private static readonly TimeSpan SettleTimeout = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(25);

    private Func<string, RatioApiFactory> _again = null!;

    private OrchestrationTestBed(RatioApiFactory factory, HttpClient client, ScriptedLlm llm)
    {
        Factory = factory;
        Client = client;
        Llm = llm;
    }

    internal RatioApiFactory Factory { get; private set; }

    internal HttpClient Client { get; private set; }

    internal ScriptedLlm Llm { get; }

    /// <summary>The model of the memory pass; it answers an empty entry list unless a test scripts it.</summary>
    internal ScriptedLlm PassLlm => Llm.PassModel!;

    internal FakeAppPeer? Peer { get; private set; }

    internal static string Key(string tool) => ConnectionKey + "__" + tool;

    /// <param name="settings">Configuration values of the test host</param>
    /// <param name="connectPeer">True to connect a fake Dictor</param>
    /// <param name="peerServerName">The server name the fake app reports</param>
    /// <param name="callDeadlineSeconds">The library's call deadline, or null for its default</param>
    /// <param name="peerReadTools">The reading tools the fake app offers in place of Dictor's</param>
    /// <param name="peerReadSchema">The input schema of those tools</param>
    /// <param name="setupMade">A connection to a fake of one of Ratio's apps is stored as a setup makes it; false leaves it as typed in</param>
    /// <param name="services">Further test services, registered after the bed's own (for example a failing memory store)</param>
    internal static async Task<OrchestrationTestBed> StartAsync(
        IReadOnlyDictionary<string, string?>? settings = null, bool connectPeer = true, string peerServerName = FakeAppPeer.ServerName,
        int? callDeadlineSeconds = null, Action<IServiceCollection>? services = null, bool reachesOutside = false,
        IReadOnlyList<string>? peerReadTools = null, string peerReadSchema = FakeAppPeer.ObjectSchema, bool setupMade = true)
    {
        await TestDatabase.ResetAsync();
        var llm = new ScriptedLlm { PassModel = new ScriptedLlm { DefaultText = ScriptedLlm.EmptyPassAnswer } };
        Action<IServiceCollection> register = collection =>
        {
            collection.RemoveAll<ILlmProviderFactory>();
            collection.AddSingleton<ILlmProviderFactory>(llm);
            if (callDeadlineSeconds is { } deadline)
            {
                collection.PostConfigure<CogiArtCommonOptions>(options => options.McpClient.CallDeadlineSeconds = deadline);
            }

            services?.Invoke(collection);
        };
        var factory = new RatioApiFactory(settings, register);
        var client = factory.CreateGuardedClient();
        (await client.PostAsJsonAsync(SetupPath, new { password = OwnerPassword })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var bed = new OrchestrationTestBed(factory, client, llm) { _again = dataRoot => new RatioApiFactory(settings, register) { DataRoot = dataRoot } };
        if (connectPeer)
        {
            var connectionId = await bed.ConnectPeerAsync(
                await FakeAppPeer.StartAsync(peerServerName, peerReadTools, peerReadSchema), reachesOutside);
            if (setupMade && RatioKnownApps.All.Any(known => known.ServerName == peerServerName))
            {
                await MarkSetupMadeAsync(connectionId);
            }
        }

        return bed;
    }

    /// <summary>Starts a run and polls it, as the UI does, until it no longer works.</summary>
    internal async Task<JsonElement> RunAsync(string message, Guid? continueRunId = null) =>
        await SettledAsync(await StartRunAsync(message, continueRunId));

    /// <summary>Starts a run with the message as one speech segment; the answer comes at once with the run working.</summary>
    internal Task<JsonElement> StartRunAsync(string message, Guid? continueRunId = null) =>
        StartBodyAsync(new { segments = new[] { Speech(message) }, continueRunId });

    /// <summary>Starts a run with the given segments and polls it until it no longer works.</summary>
    internal async Task<JsonElement> RunSegmentsAsync(object[] segments, Guid? continueRunId = null) =>
        await SettledAsync(await StartBodyAsync(new { segments, continueRunId }));

    internal static object Speech(string text) => new { kind = "Speech", text };

    internal static object Pasted(string text) => new { kind = "Pasted", text };

    private async Task<JsonElement> StartBodyAsync(object body)
    {
        var response = await Client.PostAsJsonAsync(RunsPath, body);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.Clone();
    }

    /// <summary>Polls the run until it no longer works and returns its whole view.</summary>
    internal async Task<JsonElement> SettledAsync(JsonElement started)
    {
        var runId = started.GetProperty("id").GetGuid();
        var deadline = DateTime.UtcNow + SettleTimeout;
        while (true)
        {
            var view = await ReadAsync(runId);
            if (view.GetProperty("status").GetString() != nameof(OrchestrationRunStatus.Working))
            {
                return view;
            }

            DateTime.UtcNow.ShouldBeLessThan(deadline, "the run still works");
            await Task.Delay(PollInterval);
        }
    }

    /// <summary>Polls the run until its memory part is no longer pending and returns its whole view.</summary>
    internal async Task<JsonElement> MemorySettledAsync(Guid runId)
    {
        var deadline = DateTime.UtcNow + SettleTimeout;
        while (true)
        {
            var view = await ReadAsync(runId);
            if (view.GetProperty("memory").GetProperty("state").GetString() != nameof(RunMemoryState.Pending))
            {
                return view;
            }

            DateTime.UtcNow.ShouldBeLessThan(deadline, "the memory pass still runs");
            await Task.Delay(PollInterval);
        }
    }

    internal async Task<JsonElement> ReadAsync(Guid runId, int after = 0) =>
        JsonDocument.Parse(await Client.GetStringAsync($"{RunsPath}/{runId}?after={after}")).RootElement.Clone();

    /// <summary>Decides on a waiting call (expecting 200) and polls the run until it no longer works.</summary>
    internal async Task<JsonElement> DecideAndSettleAsync(Guid runId, Guid pendingId, string decision)
    {
        var response = await DecideAsync(runId, pendingId, decision);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return await SettledAsync(JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.Clone());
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
    internal async Task<OwnerWorkLease> HoldOwnerGateAsync()
    {
        using var scope = Factory.Services.CreateScope();
        var ownerId = scope.ServiceProvider.GetRequiredService<ICurrentOwnerId>().Value;
        return (await Factory.Services.GetRequiredService<OrchestrationRunStore>().TryEnterAsync(ownerId)).ShouldNotBeNull();
    }

    /// <summary>Waits until no run of the owner works, so what a run stores after its last step is stored.</summary>
    internal async Task IdleAsync()
    {
        using var scope = Factory.Services.CreateScope();
        var ownerId = scope.ServiceProvider.GetRequiredService<ICurrentOwnerId>().Value;
        var store = Factory.Services.GetRequiredService<OrchestrationRunStore>();
        var deadline = DateTime.UtcNow + SettleTimeout;
        while (true)
        {
            using (var lease = await store.TryEnterAsync(ownerId))
            {
                if (lease is not null)
                {
                    return;
                }
            }

            DateTime.UtcNow.ShouldBeLessThan(deadline, "a run still works");
            await Task.Delay(PollInterval);
        }
    }

    internal Task<HttpResponseMessage> CancelAsync(Guid runId) => Client.PostAsync($"{RunsPath}/{runId}/cancel", null);

    internal Task<HttpResponseMessage> DecideAsync(Guid runId, Guid pendingId, string decision) =>
        Client.PostAsJsonAsync($"{RunsPath}/{runId}/confirmations/{pendingId}", new { decision });

    /// <summary>Stops the app and starts it again on the same database and data root, then signs in anew.</summary>
    internal async Task RestartAsync()
    {
        var dataRoot = Factory.DataRoot;
        Factory.KeepData = true;
        Client.Dispose();
        await Factory.DisposeAsync();
        Factory = _again(dataRoot);
        Client = Factory.CreateGuardedClient();
        (await Client.PostAsJsonAsync(LoginPath, new { password = OwnerPassword })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        await Factory.DisposeAsync();
        if (Peer is not null)
        {
            await Peer.DisposeAsync();
        }
    }

    private async Task<Guid> ConnectPeerAsync(FakeAppPeer peer, bool reachesOutside)
    {
        Peer = peer;
        var added = await Client.PostAsJsonAsync(
            ConnectionsPath, new { key = ConnectionKey, name = ConnectionName, baseUrl = Peer.BaseUrl, token = FakeAppPeer.Token, reachesOutside });
        added.StatusCode.ShouldBe(HttpStatusCode.Created, await added.Content.ReadAsStringAsync());
        var connectionId = JsonDocument.Parse(await added.Content.ReadAsStringAsync()).RootElement.GetProperty("id").GetGuid();
        var tools = JsonDocument.Parse(await Client.GetStringAsync($"{ConnectionsPath}/{connectionId}/tools")).RootElement;
        foreach (var tool in tools.EnumerateArray())
        {
            var policy = tool.GetProperty("hints").GetProperty("readOnly").ValueKind == JsonValueKind.True ? AllowedPolicy : ConfirmPolicy;
            var set = await Client.PutAsJsonAsync(
                $"/api/mcp-client/tools/{tool.GetProperty("id").GetGuid()}/policy",
                new { policy, fingerprint = tool.GetProperty("seenFingerprint").GetString() });
            set.StatusCode.ShouldBe(HttpStatusCode.NoContent, await set.Content.ReadAsStringAsync());
        }

        return connectionId;
    }

    private static async Task MarkSetupMadeAsync(Guid connectionId)
    {
        await using var context = TestDatabase.CreateContext();
        var connection = await context.Set<McpClientConnection>().SingleAsync(stored => stored.Id == connectionId);
        connection.RemoteTokenId = Guid.NewGuid();
        connection.SetupTokenSetUtc = connection.TokenSetUtc;
        connection.SetupBaseUrl = connection.BaseUrl;
        await context.SaveChangesAsync();
    }
}
