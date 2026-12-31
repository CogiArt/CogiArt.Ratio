// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Concurrent;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CogiArt.Ratio.Tests.Api;

/// <summary>
/// An OpenAI-like model service on a real loopback socket of this computer: it lists one model, answers every completion with the
/// same sentence and token numbers, and notes the path of every completion that reaches it.
/// </summary>
internal sealed class FakeLlmService : IAsyncDisposable
{
    internal const string ModelId = "fake-model";
    internal const string Answer = "Noted.";
    private const string ModelsPath = "/v1/models";
    private const string CompletionsPath = "/v1/chat/completions";
    private const string LoopbackAnyPort = "http://127.0.0.1:0";

    private readonly WebApplication _app;

    private FakeLlmService(WebApplication app, ConcurrentQueue<string> completions)
    {
        _app = app;
        Completions = completions;
    }

    internal ConcurrentQueue<string> Completions { get; }

    internal string BaseUrl => _app.Urls.Single() + "/v1/";

    internal string Endpoint => new Uri(_app.Urls.Single()).Authority;

    internal static async Task<FakeLlmService> StartAsync()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseKestrel().UseUrls(LoopbackAnyPort);
        var app = builder.Build();
        var completions = new ConcurrentQueue<string>();
        app.MapGet(ModelsPath, () => Results.Json(new { data = new[] { new { id = ModelId } } }));
        app.MapPost(CompletionsPath, (HttpContext context) =>
        {
            completions.Enqueue(context.Request.Path.Value ?? string.Empty);
            return Results.Json(new
            {
                choices = new[] { new { index = 0, message = new { role = "assistant", content = Answer }, finish_reason = "stop" } },
                usage = new { prompt_tokens = 7, completion_tokens = 2, total_tokens = 9 },
            });
        });
        await app.StartAsync();
        return new FakeLlmService(app, completions);
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();
}
