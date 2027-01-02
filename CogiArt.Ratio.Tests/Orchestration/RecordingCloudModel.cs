// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.Encodings.Web;
using System.Text.Json;
using CogiArt.Common.Api.Llm.Clients;
using CogiArt.Common.Api.Llm.Providers;
using CogiArt.Common.Api.Llm.Settings;
using CogiArt.Ratio.Api.Domain.Constants;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Shouldly;

namespace CogiArt.Ratio.Tests.Orchestration;

/// <summary>
/// Stands in front of the network for every model client: the library's real provider factory and client run, no request leaves, and
/// what would have been sent is kept as it was written on the wire. Each step answers one round of a run; every other request, and a round without a step, gets «ok».
/// </summary>
internal sealed class RecordingCloudModel
{
    private const string ProviderId = LlmProviderIds.OpenAi;
    private const string ModelId = "recorded-model";
    private const string RunMark = "You are Ratio, the owner";

    internal ConcurrentQueue<string> Sent { get; } = new();

    internal ConcurrentQueue<object> Steps { get; } = new();

    internal string AllSent => string.Join('\n', Sent);

    internal static object Text(string content) => new { role = "assistant", content };

    internal static object Call(string tool, object arguments) => new
    {
        role = "assistant",
        content = string.Empty,
        function_call = new { name = tool, arguments = JsonSerializer.Serialize(arguments) },
    };

    internal void Register(IServiceCollection services)
    {
        services.RemoveAll<ILlmProviderFactory>();
        services.AddScoped<ILlmProviderFactory>(provider => provider.GetRequiredService<LlmProviderFactory>());
        foreach (var name in LlmHttpClientNames.Guarded)
        {
            services.AddHttpClient(name).AddHttpMessageHandler(() => new Recorder(this));
        }
    }

    internal static async Task ChooseAsync(HttpClient client)
    {
        await OkAsync(client.PutAsJsonAsync($"/api/llm/providers/{ProviderId}", new { apiKey = "test-key", isEnabled = true }));
        await OkAsync(client.PostAsJsonAsync("/api/llm/models", new { modelId = ModelId, modelName = ModelId, apiModelId = ModelId, providerId = ProviderId }));
        await OkAsync(client.PutAsJsonAsync($"/api/llm/models/{ModelId}/enabled", new { isEnabled = true }));
        foreach (var task in new[] { RatioLlmTaskKeys.Orchestration, RatioLlmTaskKeys.MemoryPass })
        {
            await OkAsync(client.PutAsJsonAsync($"/api/llm/tasks/{task}", new { modelId = ModelId }));
        }
    }

    private static async Task OkAsync(Task<HttpResponseMessage> sending)
    {
        var response = await sending;
        response.IsSuccessStatusCode.ShouldBeTrue($"{response.RequestMessage!.RequestUri}: {response.StatusCode} {await response.Content.ReadAsStringAsync()}");
    }

    private sealed class Recorder(RecordingCloudModel model) : DelegatingHandler
    {
        private const string CompletionsEnd = "/chat/completions";
        private static readonly JsonSerializerOptions Readable = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (!request.RequestUri!.AbsolutePath.EndsWith(CompletionsEnd, StringComparison.Ordinal))
            {
                return new HttpResponseMessage(HttpStatusCode.NotFound) { RequestMessage = request };
            }

            using var body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(cancellationToken));
            var sent = JsonSerializer.Serialize(body.RootElement, Readable);
            model.Sent.Enqueue(sent);
            var message = sent.Contains(RunMark, StringComparison.Ordinal) && model.Steps.TryDequeue(out var step) ? step : Text("ok");
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                RequestMessage = request,
                Content = JsonContent.Create(new
                {
                    choices = new[] { new { index = 0, message, finish_reason = "stop" } },
                    usage = new { prompt_tokens = 7, completion_tokens = 2, total_tokens = 9 },
                }),
            };
        }
    }
}
