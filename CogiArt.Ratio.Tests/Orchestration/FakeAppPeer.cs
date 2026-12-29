// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Concurrent;
using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using CogiArt.Ratio.Api.Domain.Constants;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Protocol;

namespace CogiArt.Ratio.Tests.Orchestration;

/// <summary>
/// An in-process MCP server that plays another app (built from the MCP SDK alone, as the library's test peer): Kestrel on a free
/// loopback port, stateless Streamable HTTP, a bearer token it expects (else 401), Dictor's server name (so Ratio counts it as
/// Dictor), the tools <see cref="ListTool"/> (no tool of Dictor, for any text), <see cref="ListDraftsTool"/>,
/// <see cref="GetDraftTool"/> and <see cref="GetWritingResultTool"/> (read-only) and
/// <see cref="CreateDraftTool"/> and
/// <see cref="ReviseDraftTool"/> (write), a call handler the test can change, and the names of the tools that were called. Like the
/// library's test peer it can misbehave on the wire: answer tools/call with a status of its own (the tool does not run), stall a
/// tools/call after its request arrived (200 with an event-stream header, then nothing), or hold every request before tools/call (so a
/// cancel lands before the call left the client). It never is the live Dictor (5090) or Klacks.Stt (5095).
/// </summary>
internal sealed class FakeAppPeer : IAsyncDisposable
{
    internal const string Route = "/mcp";
    internal const string ListTool = "list_items";
    internal const string ListDraftsTool = DictorListProtocol.ListDrafts;
    internal const string GetDraftTool = DictorListProtocol.GetDraft;
    internal const string CreateDraftTool = DictorJobProtocol.CreateDraft;
    internal const string GetWritingResultTool = DictorJobProtocol.GetWritingResult;
    internal const string ReviseDraftTool = DictorJobProtocol.ReviseDraft;
    internal const string ServerName = RatioKnownApps.DictorServerName;
    internal const string ServerVersion = "1.0.0";
    internal const string Token = "fake-peer-token-0123456789abcdef";
    internal const string ToolsCallMethod = "tools/call";
    internal const string ServerErrorBody = "PEER-SERVER-ERROR-BODY-5c1e";
    private const string LoopbackAnyPort = "http://127.0.0.1:0";
    private const string EventStreamType = "text/event-stream";
    private const string MethodKey = "method";
    private const string BearerPrefix = "Bearer ";
    private const string SearchTool = "search_web";
    private const string VisusServer = "cogiart-visus";
    internal const string NoInputSchema = "{\"type\":\"object\",\"properties\":{},\"additionalProperties\":false}";
    internal const string ObjectSchema = "{\"type\":\"object\",\"properties\":{\"filter\":{\"type\":\"string\"}}}";
    private const string JobSchema = "{\"type\":\"object\",\"properties\":{\"jobId\":{\"type\":\"string\"}},\"required\":[\"jobId\"]}";
    private const string DraftSchema = "{\"type\":\"object\",\"properties\":{\"text\":{\"type\":\"string\"}},\"required\":[\"text\"]}";

    private readonly WebApplication _app;

    private FakeAppPeer(WebApplication app) => _app = app;

    internal string BaseUrl { get; private set; } = string.Empty;

    internal Func<CallToolRequestParams, CallToolResult> OnCall { get; set; } = request => Text("ok:" + request.Name);

    internal ConcurrentQueue<string> CalledTools { get; } = new();

    /// <summary>Every JSON-RPC method that reached the peer past the token check, in order.</summary>
    internal ConcurrentQueue<string> Methods { get; } = new();

    /// <summary>When set, a tools/call request is answered with this status and a fixed body; the tool does not run.</summary>
    internal int? CallStatus { get; set; }

    /// <summary>When set, every request is answered with 503, as by a proxy with no app behind it.</summary>
    internal bool Down { get; set; }

    /// <summary>When set, a tools/call request gets 200 with an event-stream header, then nothing more until the client gives up.</summary>
    internal bool StallCalls { get; set; }

    /// <summary>When set, the next tools/call request alone is answered with this status; the tool does not run.</summary>
    internal int? NextCallStatus { get; set; }

    /// <summary>When set, the connection of the next tools/call request alone is dropped.</summary>
    internal bool AbortNextCall { get; set; }

    /// <summary>When set, every request other than tools/call is held until the client gives up; <see cref="Held"/> completes at the first.</summary>
    internal bool HoldBeforeCall { get; set; }

    internal TaskCompletionSource Held { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    internal int CallsOf(string tool) => CalledTools.Count(name => name == tool);

    /// <param name="serverName">The server name the peer reports at initialize</param>
    /// <param name="readTools">The names of the reading tools it offers in place of the tools of Dictor</param>
    /// <param name="readSchema">The input schema of those reading tools</param>
    internal static async Task<FakeAppPeer> StartAsync(
        string serverName = ServerName, IReadOnlyList<string>? readTools = null, string readSchema = ObjectSchema)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Configuration.Sources.Clear();
        builder.Configuration.AddInMemoryCollection();
        builder.Logging.ClearProviders();
        builder.WebHost.UseKestrel().UseUrls(LoopbackAnyPort);
        FakeAppPeer? self = null;
        builder.Services.AddMcpServer(options => options.ServerInfo = new Implementation { Name = serverName, Version = ServerVersion })
            .WithHttpTransport(transport => transport.Stateless = true)
            .WithListToolsHandler((_, _) => ValueTask.FromResult(new ListToolsResult { Tools = readTools is null ? Tools() : ReadTools(readTools, readSchema, serverName == VisusServer) }))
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

            var method = await MethodAsync(context.Request);
            self.Methods.Enqueue(method);
            if (await self.MisbehaveAsync(context, method))
            {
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

    private static async Task<string> MethodAsync(HttpRequest request)
    {
        if (!HttpMethods.IsPost(request.Method))
        {
            return request.Method;
        }

        request.EnableBuffering();
        using var reader = new StreamReader(request.Body, leaveOpen: true);
        var body = await reader.ReadToEndAsync();
        request.Body.Position = 0;
        try
        {
            return JsonNode.Parse(body) is JsonObject message && message[MethodKey] is JsonValue method && method.TryGetValue<string>(out var name)
                ? name
                : string.Empty;
        }
        catch (JsonException)
        {
            return string.Empty;
        }
    }

    private static Task UntilAbortedAsync(HttpContext context) =>
        Task.Delay(Timeout.Infinite, context.RequestAborted).ContinueWith(_ => { }, TaskScheduler.Default);

    private async Task<bool> MisbehaveAsync(HttpContext context, string method)
    {
        if (Down)
        {
            context.Response.StatusCode = (int)HttpStatusCode.ServiceUnavailable;
            return true;
        }

        if (method != ToolsCallMethod)
        {
            if (!HoldBeforeCall)
            {
                return false;
            }

            Held.TrySetResult();
            await UntilAbortedAsync(context);
            return true;
        }

        if (AbortNextCall)
        {
            AbortNextCall = false;
            context.Abort();
            return true;
        }

        if (NextCallStatus is { } once)
        {
            NextCallStatus = null;
            context.Response.StatusCode = once;
            return true;
        }

        if (CallStatus is { } status)
        {
            context.Response.StatusCode = status;
            await context.Response.WriteAsync(ServerErrorBody);
            return true;
        }

        if (!StallCalls)
        {
            return false;
        }

        context.Response.StatusCode = (int)HttpStatusCode.OK;
        context.Response.ContentType = EventStreamType;
        await context.Response.Body.FlushAsync(context.RequestAborted);
        await UntilAbortedAsync(context);
        return true;
    }

    private static List<Tool> ReadTools(IReadOnlyList<string> names, string schema, bool visus) =>
        [.. names.Select(name => visus && name == SearchTool ? Searching(schema) : Tool(name, "Reads.", schema, readOnly: true))];

    private static Tool Searching(string schema)
    {
        var tool = Tool(SearchTool, "Searches.", schema, readOnly: false);
        tool.Annotations = new ToolAnnotations { ReadOnlyHint = false, DestructiveHint = false, OpenWorldHint = true };
        return tool;
    }

    private static List<Tool> Tools() =>
    [
        Tool(ListTool, "Lists the items.", ObjectSchema, readOnly: true),
        Tool(ListDraftsTool, "Lists the drafts.", ObjectSchema, readOnly: true),
        Tool(GetDraftTool, "Reads one draft.", ObjectSchema, readOnly: true),
        Tool(GetWritingResultTool, "Waits for a writing job.", JobSchema, readOnly: true),
        Tool(CreateDraftTool, "Creates a draft.", DraftSchema, readOnly: false),
        Tool(ReviseDraftTool, "Revises a draft.", DraftSchema, readOnly: false),
    ];

    private static Tool Tool(string name, string description, string schema, bool readOnly) => new()
    {
        Name = name,
        Description = description,
        InputSchema = JsonDocument.Parse(schema).RootElement.Clone(),
        Annotations = new ToolAnnotations { ReadOnlyHint = readOnly, DestructiveHint = false, IdempotentHint = readOnly, OpenWorldHint = false },
    };
}
