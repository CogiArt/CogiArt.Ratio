// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Presentation.Hosting;
using CogiArt.Ratio.Tests.Integration;
using Shouldly;

namespace CogiArt.Ratio.Tests.Api;

/// <summary>
/// The daily count of model calls in the real app: a message of the owner, answered through the library's own provider factory by a
/// fake model service on loopback, raises today's row, and <c>GET api/llm/usage/today</c> answers it.
/// </summary>
[TestFixture]
[NonParallelizable]
public class LlmDailyUsageApiTests
{
    private const string UsagePath = "/api/llm/usage/today";
    private const string RunsPath = "/api/runs";
    private const string ProviderId = "testlab";
    private static readonly TimeSpan SettleTimeout = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(25);

    [Test]
    public async Task A_message_of_the_owner_raises_todays_count()
    {
        await TestDatabase.ResetAsync();
        await using var model = await FakeLlmService.StartAsync();
        await using var factory = new RatioApiFactory(
            new Dictionary<string, string?> { [$"{RatioOutboundGuard.EndpointsKey}:0"] = model.Endpoint });
        using var client = factory.CreateGuardedClient();
        await ExpectAsync(await client.PostAsJsonAsync("/api/session/setup", new { password = "usage-owner-password-51c8" }));
        await ExpectAsync(await client.PostAsJsonAsync("/api/llm/providers", new
        {
            providerId = ProviderId, providerName = "Testlab", apiKey = "test-key", requiresApiKey = true,
            baseUrl = model.BaseUrl, isEnabled = true, priority = 1,
        }));
        await ExpectAsync(await client.PostAsync($"/api/llm/providers/{ProviderId}/models/sync", null));
        await ExpectAsync(await client.PutAsJsonAsync(
            "/api/llm/tasks/orchestration", new { modelId = $"{ProviderId}-{FakeLlmService.ModelId}" }));
        var callsBefore = (await JsonAsync(client, UsagePath)).GetProperty("calls").GetInt64();
        var sentBefore = model.Completions.Count;

        var started = await client.PostAsJsonAsync(RunsPath, new { segments = new[] { new { kind = "Pasted", text = "What is there?" } } });
        started.StatusCode.ShouldBe(HttpStatusCode.OK, await started.Content.ReadAsStringAsync());
        var runId = JsonDocument.Parse(await started.Content.ReadAsStringAsync()).RootElement.GetProperty("id").GetGuid();
        var run = await SettledAsync(client, runId);

        run.GetProperty("status").GetString().ShouldBe(nameof(OrchestrationRunStatus.Answered), run.ToString());
        var sent = model.Completions.Count - sentBefore;
        sent.ShouldBeGreaterThan(0);
        var today = await JsonAsync(client, UsagePath);
        today.GetProperty("counted").GetBoolean().ShouldBeTrue();
        (today.GetProperty("calls").GetInt64() - callsBefore).ShouldBe(sent);
        today.GetProperty("inputTokens").GetInt64().ShouldBeGreaterThan(0);
    }

    private static async Task<JsonElement> SettledAsync(HttpClient client, Guid runId)
    {
        var deadline = DateTime.UtcNow + SettleTimeout;
        while (true)
        {
            var view = await JsonAsync(client, $"{RunsPath}/{runId}");
            if (view.GetProperty("status").GetString() != nameof(OrchestrationRunStatus.Working)
                && view.GetProperty("memory").GetProperty("state").GetString() != nameof(RunMemoryState.Pending))
            {
                return view;
            }

            DateTime.UtcNow.ShouldBeLessThan(deadline, "the run still works");
            await Task.Delay(PollInterval);
        }
    }

    private static async Task ExpectAsync(HttpResponseMessage response) =>
        response.IsSuccessStatusCode.ShouldBeTrue($"{response.RequestMessage!.RequestUri}: {response.StatusCode} {await response.Content.ReadAsStringAsync()}");

    private static async Task<JsonElement> JsonAsync(HttpClient client, string path) =>
        JsonDocument.Parse(await client.GetStringAsync(path)).RootElement.Clone();
}
