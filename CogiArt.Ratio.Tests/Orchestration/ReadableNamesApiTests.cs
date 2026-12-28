// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using CogiArt.Common.Api.Mcp.Tokens;
using CogiArt.Common.Api.McpClient.Run;
using CogiArt.Common.Api.McpClient.Service;
using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Protocol;
using Shouldly;

namespace CogiArt.Ratio.Tests.Orchestration;

/// <summary>
/// The names Auditus gives beside an answer of the connection a setup made: the owner's view carries them beside the messages, and
/// nothing else ever does: no request to a model, no argument to another app, no memory pass, no log, no session opened with a
/// recovery code. All names are invented.
/// </summary>
[TestFixture]
[NonParallelizable]
public class ReadableNamesApiTests
{
    private const string Name = "Vera Sentinelname";
    private const string Changed = "Otto Sentinelname";
    private const string Token = "NAME-0412";
    private const string NotesTool = "list_notes";
    private const string Sentinel = "Sentinelname";
    private const string ConversationsPath = "/api/conversations";
    private const string Answer = Token + " wrote about the invoice.";
    private static readonly string NotesKey = AuditusConnection.App + "__" + NotesTool;
    private static readonly TimeSpan TokenLifetime = TimeSpan.FromDays(90);

    [Test]
    public async Task The_owner_gets_the_names_beside_the_messages_and_no_model_ever_does()
    {
        var logs = new CapturingLoggerProvider();
        await using var bed = await OrchestrationTestBed.StartAsync(
            connectPeer: false, services: services => services.AddLogging(logging => logging.AddProvider(logs)));
        await using var auditus = await PairAsync(bed, Name);
        Script(bed, Answer);

        var run = await bed.RunAsync("What came in?");
        var runId = run.GetProperty("id").GetGuid();
        run = await bed.MemorySettledAsync(runId);

        NamesOf(run).ShouldBe(new Dictionary<string, string> { [Token] = Name });
        run.GetProperty("messages").GetRawText().ShouldNotContain(Sentinel);
        run.GetProperty("messages")[1].GetProperty("text").GetString().ShouldBe(Answer);

        await bed.RestartAsync();
        NamesOf(await bed.ReadAsync(runId)).ShouldBe(new Dictionary<string, string> { [Token] = Name });
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text("Still " + Token + "."));
        var next = await bed.RunAsync("And now?", runId);
        NamesOf(next).ShouldBe(new Dictionary<string, string> { [Token] = Name });
        await bed.MemorySettledAsync(next.GetProperty("id").GetGuid());

        bed.Llm.AllText.ShouldNotContain(Sentinel);
        bed.PassLlm.AllText.ShouldNotContain(Sentinel);
        logs.AllText.ShouldNotContain(Sentinel);
        var list = await bed.Client.GetStringAsync(ConversationsPath);
        var overview = JsonDocument.Parse(list).RootElement.GetProperty("conversations")[0];
        overview.GetProperty("names").GetProperty(Token).GetString().ShouldBe(Name);
        overview.GetProperty("searchText").GetString().ShouldNotContain(Sentinel);
    }

    [Test]
    public async Task A_placeholder_that_stood_for_two_values_in_one_conversation_is_unknown()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        await using var auditus = await PairAsync(bed, Name);
        Script(bed, Answer);
        var first = (await bed.RunAsync("What came in?")).GetProperty("id").GetGuid();
        auditus.OnCall = _ => Notes(Changed);
        Script(bed, Answer);

        var next = await bed.RunAsync("Again?", first);

        var unknown = new Dictionary<string, string> { [Token] = string.Empty };
        NamesOf(next).ShouldBe(unknown);
        NamesOf(await bed.ReadAsync(first)).ShouldBe(unknown);
    }

    [Test]
    public async Task A_placeholder_given_without_a_value_after_a_restart_takes_the_earlier_name_away()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        await using var auditus = await PairAsync(bed, Name);
        Script(bed, Answer);
        var first = (await bed.RunAsync("What came in?")).GetProperty("id").GetGuid();
        await bed.MemorySettledAsync(first);
        await bed.RestartAsync();
        auditus.OnCall = _ => Notes(string.Empty);
        Script(bed, Answer);

        var next = await bed.RunAsync("Again?", first);

        NamesOf(next).ShouldBe(new Dictionary<string, string> { [Token] = string.Empty });
        next.GetRawText().ShouldNotContain(Sentinel);
        (await bed.Client.GetStringAsync(ConversationsPath)).ShouldNotContain(Sentinel);
    }

    [Test]
    public async Task A_connection_the_owner_typed_in_cannot_give_names()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: true, peerServerName: RatioKnownApps.AuditusServerName);
        bed.Peer!.OnCall = _ => Notes(Name);
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(OrchestrationTestBed.Key(FakeAppPeer.ListTool)));
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text(Answer));

        var run = await bed.RunAsync("What came in?");

        run.TryGetProperty("names", out _).ShouldBeFalse();
        (await StoredAsync()).ShouldNotContain(Sentinel);
        bed.Llm.AllText.ShouldNotContain(Sentinel);
    }

    [Test]
    public async Task An_answer_without_names_leaves_the_run_and_the_model_as_before()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        await using var auditus = await PairAsync(bed, Name);
        auditus.OnCall = _ => FakeAppPeer.Text(Token + " wrote.");
        Script(bed, Answer);

        var run = await bed.RunAsync("What came in?");

        run.TryGetProperty("names", out _).ShouldBeFalse();
        (await StoredAsync()).ShouldNotContain("\"names\"");
    }

    [Test]
    public async Task An_answer_with_an_empty_list_marks_the_conversation_as_one_with_names()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        await using var auditus = await PairAsync(bed, Name);
        auditus.OnCall = _ => Answering(new JsonObject());
        Script(bed, Answer);

        var run = await bed.RunAsync("What came in?");

        NamesOf(run).ShouldBeEmpty();
    }

    [Test]
    public async Task Another_app_and_a_confirmed_call_get_the_placeholder_and_never_the_name()
    {
        await using var bed = await OrchestrationTestBed.StartAsync();
        await using var auditus = await PairAsync(bed, Name);
        var sent = new List<string>();
        bed.Peer!.OnCall = request =>
        {
            sent.Add(JsonSerializer.Serialize(request.Arguments));
            return FakeAppPeer.Text("{\"status\":\"done\"}");
        };
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(NotesKey));
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(OrchestrationTestBed.Key(FakeAppPeer.CreateDraftTool), new { text = "To " + Token }));
        var waiting = await bed.RunAsync("Answer " + Token);
        var card = waiting.GetProperty("pending")[0];
        card.GetRawText().ShouldNotContain(Sentinel);
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text("Drafted for " + Token + "."));

        await bed.DecideAndSettleAsync(waiting.GetProperty("id").GetGuid(), card.GetProperty("id").GetGuid(), "Approve");

        sent.ShouldHaveSingleItem().ShouldContain(Token);
        sent[0].ShouldNotContain(Sentinel);
        bed.Llm.AllText.ShouldNotContain(Sentinel);
    }

    [Test]
    public async Task A_session_opened_with_a_recovery_code_gets_no_names()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        await using var auditus = await PairAsync(bed, Name);
        Script(bed, Answer);
        var runId = (await bed.RunAsync("What came in?")).GetProperty("id").GetGuid();
        await using (var context = TestDatabase.CreateContext())
        {
            await context.Database.ExecuteSqlAsync($"UPDATE owner_session SET recovery_restricted = {true}");
        }

        var run = await bed.ReadAsync(runId);
        var list = await bed.Client.GetStringAsync(ConversationsPath);

        run.TryGetProperty("names", out _).ShouldBeFalse();
        run.GetRawText().ShouldNotContain(Sentinel);
        list.ShouldNotContain(Sentinel);
    }

    [Test]
    public async Task Deleting_a_conversation_deletes_its_names()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        await using var auditus = await PairAsync(bed, Name);
        Script(bed, Answer);
        var run = await bed.RunAsync("What came in?");
        await bed.MemorySettledAsync(run.GetProperty("id").GetGuid());
        (await StoredAsync()).ShouldContain(Sentinel);
        var list = JsonDocument.Parse(await bed.Client.GetStringAsync(ConversationsPath)).RootElement;

        (await bed.Client.DeleteAsync($"{ConversationsPath}/{list.GetProperty("conversations")[0].GetProperty("id").GetGuid()}"))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await StoredAsync()).ShouldNotContain(Sentinel);
    }

    private static void Script(OrchestrationTestBed bed, string answer)
    {
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(NotesKey));
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text(answer));
    }

    private static CallToolResult Notes(string name) => Answering(new JsonObject { [Token] = name });

    private static CallToolResult Answering(JsonObject names) => new()
    {
        Content = [new TextContentBlock { Text = Token + " wrote." }],
        Meta = new JsonObject { [McpClientReadableNames.MetaKey] = names },
    };

    private static async Task<FakeAppPeer> PairAsync(OrchestrationTestBed bed, string name)
    {
        var peer = await FakeAppPeer.StartAsync(RatioKnownApps.AuditusServerName, [.. AuditusConnection.Tools]);
        peer.OnCall = _ => Notes(name);
        await using var scope = bed.Factory.Services.CreateAsyncScope();
        var secret = new McpTokenRenewal(Guid.NewGuid(), FakeAppPeer.Token[^4..], DateTime.UtcNow + TokenLifetime, FakeAppPeer.Token);
        var result = await scope.ServiceProvider.GetRequiredService<McpClientSetupService>()
            .PairAsync(AuditusConnection.App, peer.BaseUrl, secret, again: false, CancellationToken.None);
        result.Outcome.ShouldBe(McpClientSetupOutcome.Ready);
        return peer;
    }

    private static Dictionary<string, string> NamesOf(JsonElement run) =>
        run.GetProperty("names").EnumerateObject().ToDictionary(pair => pair.Name, pair => pair.Value.GetString()!);

    private static async Task<string> StoredAsync()
    {
        await using var context = TestDatabase.CreateContext();
        var rows = await context.Database.SqlQuery<string>($"SELECT data::text AS \"Value\" FROM conversation_runs").ToListAsync();
        return string.Join("\n", rows);
    }
}
