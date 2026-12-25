// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Concurrent;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CogiArt.Ratio.Tests.Api;

/// <summary>
/// A speech service on a real loopback socket of this computer: it answers the health check and lists one model, and notes the path
/// of every request that reaches it.
/// </summary>
internal sealed class FakeLocalSpeechService : IAsyncDisposable
{
    internal const string ModelId = "fake-speech-model";
    internal const string HealthPath = "/health";
    internal const string ModelsPath = "/v1/models";
    private const string LoopbackAnyPort = "http://127.0.0.1:0";

    private readonly WebApplication _app;

    private FakeLocalSpeechService(WebApplication app, ConcurrentQueue<string> paths)
    {
        _app = app;
        Paths = paths;
    }

    internal ConcurrentQueue<string> Paths { get; }

    internal string BaseUrl => _app.Urls.Single() + "/";

    internal static async Task<FakeLocalSpeechService> StartAsync()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseKestrel().UseUrls(LoopbackAnyPort);
        var app = builder.Build();
        var paths = new ConcurrentQueue<string>();
        app.Use((context, following) =>
        {
            paths.Enqueue(context.Request.Path.Value ?? string.Empty);
            return following(context);
        });
        app.MapGet(HealthPath, () => Results.Ok());
        app.MapGet(ModelsPath, () => Results.Json(new { data = new[] { new { id = ModelId } } }));
        await app.StartAsync();
        return new FakeLocalSpeechService(app, paths);
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();
}
