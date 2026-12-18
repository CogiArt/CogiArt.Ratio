// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Concurrent;
using System.Net;
using System.Text.Json;
using Klacks.Regista.Api.Domain.Constants;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Protocol;

namespace Klacks.Regista.Tests.Orchestration;

/// <summary>
/// An in-process MCP server that plays another app (built from the MCP SDK alone, as the library's test peer): Kestrel on a free
/// loopback port, stateless Streamable HTTP, a bearer token it expects (else 401), Pennino's server name (so Regista counts it as
/// Pennino), the tools <see cref="ListTool"/>, <see cref="GetDraftTool"/> and <see cref="GetWritingResultTool"/> (read-only) and
/// <see cref="CreateDraftTool"/> (writes), a call handler the test can change, and the names of the tools that were called. It never is
/// the live Pennino (5090) or Klacks.Stt (5095).
/// </summary>
internal sealed class FakeAppPeer : IAsyncDisposable
{
    internal const string Route = "/mcp";
    internal const string ListTool = "list_items";
    internal const string GetDraftTool = "get_draft";
    internal const string CreateDraftTool = PenninoJobProtocol.CreateDraft;
    internal const string GetWritingResultTool = PenninoJobProtocol.GetWritingResult;
    internal const string ServerName = RegistaKnownApps.PenninoServerName;
    internal const string ServerVersion = "1.0.0";
    internal const string Token = "fake-peer-token-0123456789abcdef";
    private const string LoopbackAnyPort = "http://127.0.0.1:0";
    private const string BearerPrefix = "Bearer ";
    private const string ObjectSchema = "{\"type\":\"object\",\"properties\":{\"filter\":{\"type\":\"string\"}}}";
    private const string JobSchema = "{\"type\":\"object\",\"properties\":{\"jobId\":{\"type\":\"string\"}},\"required\":[\"jobId\"]}";
    private const string DraftSchema = "{\"type\":\"object\",\"properties\":{\"text\":{\"type\":\"string\"}},\"required\":[\"text\"]}";

    private readonly WebApplication _app;

    private FakeAppPeer(WebApplication app) => _app = app;

    internal string BaseUrl { get; private set; } = string.Empty;

    internal Func<CallToolRequestParams, CallToolResult> OnCall { get; set; } = request => Text("ok:" + request.Name);

    internal ConcurrentQueue<string> CalledTools { get; } = new();

    internal int CallsOf(string tool) => CalledTools.Count(name => name == tool);

    /// <param name="serverName">The server name the peer reports at initialize</param>
    internal static async Task<FakeAppPeer> StartAsync(string serverName = ServerName)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Configuration.Sources.Clear();
        builder.Configuration.AddInMemoryCollection();
        builder.Logging.ClearProviders();
        builder.WebHost.UseKestrel().UseUrls(LoopbackAnyPort);
        FakeAppPeer? self = null;
        builder.Services.AddMcpServer(options => options.ServerInfo = new Implementation { Name = serverName, Version = ServerVersion })
            .WithHttpTransport(transport => transport.Stateless = true)
            .WithListToolsHandler((_, _) => ValueTask.FromResult(new ListToolsResult { Tools = Tools() }))
            .WithCallToolHandler((request, _) =>
            {
                self!.CalledTools.Enqueue(request.Params!.Name);
                return ValueTask.FromResult(self.OnCall(request.Params!));
            });
        var app = builder.Build();
        self = new FakeAppPeer(app);
        app.Use(async (context, next) =>
        {
            if (context.Request.Headers.Authorization.ToString() != BearerPrefix + Token)
            {
                context.Response.StatusCode = (int)HttpStatusCode.Unauthorized;
                return;
            }

            await next();
        });
        app.MapMcp(Route);
        await app.StartAsync();
        var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
        self.BaseUrl = new Uri(address).GetLeftPart(UriPartial.Authority) + Route;
        return self;
    }

    internal static CallToolResult Text(string text) => new() { Content = [new TextContentBlock { Text = text }] };

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    private static List<Tool> Tools() =>
    [
        Tool(ListTool, "Lists the items.", ObjectSchema, readOnly: true),
        Tool(GetDraftTool, "Reads one draft.", ObjectSchema, readOnly: true),
        Tool(GetWritingResultTool, "Waits for a writing job.", JobSchema, readOnly: true),
        Tool(CreateDraftTool, "Creates a draft.", DraftSchema, readOnly: false),
    ];

    private static Tool Tool(string name, string description, string schema, bool readOnly) => new()
    {
        Name = name,
        Description = description,
        InputSchema = JsonDocument.Parse(schema).RootElement.Clone(),
        Annotations = new ToolAnnotations { ReadOnlyHint = readOnly, DestructiveHint = false, IdempotentHint = readOnly, OpenWorldHint = false },
    };
}
