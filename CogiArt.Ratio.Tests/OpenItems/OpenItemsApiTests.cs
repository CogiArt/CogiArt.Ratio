// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using CogiArt.Common.Api.Mcp.Tools;
using CogiArt.Common.Api.McpClient.Run;
using CogiArt.Ratio.Api.Application.OpenItems;
using CogiArt.Ratio.Tests.Integration;
using CogiArt.Ratio.Tests.Orchestration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Protocol;
using Shouldly;

namespace CogiArt.Ratio.Tests.OpenItems;

/// <summary>
/// The list "Still open" over HTTP with a fake Dictor and a fake Auditus: what it shows, that it asks Dictor first and with fixed arguments, calls only what the
/// owner allowed, starts no model, and that its texts reach no prompt, no table and no log. All texts are invented.
/// </summary>
[TestFixture]
[NonParallelizable]
public class OpenItemsApiTests
{
    private const string ListPath = "/api/open-items";
    private const string Sentinel = "Sentinelword";
    private const int AuditusCut = 8_000;
    private const string Token = "NAME-0412";
    private const string Name = "Vera Sentinelname";
    private readonly Guid _order = Guid.NewGuid();
    private readonly Guid _note = Guid.NewGuid();
    private readonly List<CallToolRequestParams> _calls = [];
    private SteppedClock _clock = null!;
    private string _orderDraft = null!;
    private string _noteState = null!;
    private bool _noteListed;
    private bool _noteGone;

    [SetUp]
    public void Reset()
    {
        _calls.Clear();
        _clock = new SteppedClock(new DateTimeOffset(2027, 1, 5, 8, 0, 0, TimeSpan.Zero));
        _orderDraft = "AwaitingRelease";
        _noteState = "Open";
        _noteListed = true;
        _noteGone = false;
    }

    [Test]
    public async Task The_list_shows_both_apps_and_asks_dictor_first_without_any_model()
    {
        await using var bed = await StartAsync();
        await using var auditus = await PairedAuditus.PairAsync(bed, Auditus);

        var list = await ReadAsync(bed);

        var open = list.GetProperty("open").EnumerateArray().ToList();
        open.Select(item => item.GetProperty("source").GetString()).ShouldBe(["Auditus", "Dictor"]);
        open[0].GetProperty("title").GetString().ShouldBe(Token + " " + Sentinel);
        open[0].GetProperty("link").GetString().ShouldBe(new Uri(auditus.BaseUrl).GetLeftPart(UriPartial.Authority) + "/notes/" + _note);
        open[1].GetProperty("title").GetString().ShouldBe("Offer " + Sentinel);
        open[1].GetProperty("kind").GetString().ShouldBe("DraftWaiting");
        list.GetProperty("names").GetProperty(Token).GetString().ShouldBe(Name);
        list.GetProperty("sources").EnumerateArray().Select(source => source.GetProperty("state").GetString()).ShouldBe(["Read", "Read"]);
        _calls.Select(call => call.Name).ShouldBe(["list_drafts", "list_notes", "list_notes"]);
        JsonSerializer.Serialize(_calls[0].Arguments).ShouldBe("{\"state\":\"all\",\"limit\":50}");
        bed.Llm.AllText.ShouldBeEmpty();
        bed.PassLlm.AllText.ShouldBeEmpty();
    }

    [Test]
    public async Task The_texts_reach_no_prompt_no_table_and_no_log()
    {
        var logs = new CapturingLoggerProvider();
        await using var bed = await StartAsync(services => services.AddLogging(logging => logging.AddProvider(logs)));
        await using var auditus = await PairedAuditus.PairAsync(bed, Auditus);
        var runId = await AskedAsync(bed, "Good morning");

        (await ReadAsync(bed)).GetRawText().ShouldContain(Sentinel);
        await AskedAsync(bed, "What is still open?", runId);
        await AskedAsync(bed, "And in a new conversation?");

        foreach (var text in new[] { bed.Llm.AllText, bed.PassLlm.AllText, logs.AllText })
        {
            text.ShouldNotContain("Sentinel");
            text.ShouldNotContain(_order.ToString());
            text.ShouldNotContain(_note.ToString());
        }

        bed.Llm.AllText.ShouldContain("What is still open?");
        await using var context = TestDatabase.CreateContext();
        foreach (var table in new[]
            { "open_items", "mcp_client_call", "conversation_runs", "action_runs", "action_calls", "action_call_arguments", "memory_items", "memory_candidates" })
        {
#pragma warning disable EF1002 // The names above are constants of this test.
            var rows = await context.Database.SqlQueryRaw<string>($"SELECT coalesce(string_agg(t::text, ' '), '') AS \"Value\" FROM {table} t").SingleAsync();
#pragma warning restore EF1002
            rows.ShouldNotContain("Sentinel", customMessage: table);
        }
    }

    [Test]
    public async Task A_note_that_leaves_the_list_ends_only_when_auditus_says_so()
    {
        await using var bed = await StartAsync();
        await using var auditus = await PairedAuditus.PairAsync(bed, Auditus);
        await ReadAsync(bed);
        _noteListed = false;

        var still = await LaterAsync(bed);
        still.GetProperty("open").GetArrayLength().ShouldBe(2);
        _calls[^1].Name.ShouldBe("get_note");

        _noteGone = true;
        var unread = await LaterAsync(bed);
        var kept = unread.GetProperty("open").EnumerateArray().Single(item => item.GetProperty("source").GetString() == "Auditus");
        kept.GetProperty("title").GetString().ShouldBe(Token + " " + Sentinel);
        kept.GetProperty("kind").ValueKind.ShouldBe(JsonValueKind.Null);
        unread.GetProperty("names").GetProperty(Token).GetString().ShouldBe(Name);
        _noteGone = false;
        _noteState = "Done";
        var ended = (await LaterAsync(bed)).GetProperty("ended").EnumerateArray().ToList().ShouldHaveSingleItem();
        ended.GetProperty("end").GetString().ShouldBe("ReadDone");
        ended.GetProperty("title").GetString().ShouldBe(Token + " " + Sentinel);
    }

    [TestCase(2_000, new[] { 10, 5, 2 }, 4)]
    [TestCase(9_000, new[] { 10, 5, 2, 1 }, 0)]
    public async Task A_list_too_long_for_one_answer_is_asked_for_again_and_shorter(int gistChars, int[] asked, int shown)
    {
        await using var bed = await StartAsync();
        await using var auditus = await PairedAuditus.PairAsync(bed, request =>
        {
            _calls.Add(request);
            var take = request.Arguments!["take"].GetInt32();
            var notes = Enumerable.Range(0, take).Select(_ =>
            {
                var note = OpenItemSamples.Note(Guid.NewGuid());
                note["gist"] = new string('x', gistChars);
                return (JsonNode?)note;
            });
            var text = McpUntrustedFrame.Wrap(OpenItemSamples.Notes(true, [.. notes])).ToJsonString();
            return FakeAppPeer.Text(text.Length <= AuditusCut ? text : text[..AuditusCut] + " [result truncated]");
        });

        var list = await ReadAsync(bed);

        _calls.Where(call => call.Name == "list_notes").Select(call => call.Arguments!["take"].GetInt32()).ShouldBe([.. asked, .. asked]);
        list.GetProperty("open").EnumerateArray().Count(item => item.GetProperty("source").GetString() == "Auditus").ShouldBe(shown);
        var source = list.GetProperty("sources")[1];
        (source.GetProperty("state").GetString(), source.GetProperty("hasMore").GetBoolean()).ShouldBe(("Read", true));
    }

    [Test]
    public async Task A_name_is_unknown_when_another_answer_uses_its_placeholder_without_naming_it()
    {
        await using var bed = await StartAsync();
        await using var auditus = await PairedAuditus.PairAsync(bed, request =>
            _calls.Count(call => call.Name == "list_notes") == 0
                ? Auditus(request)
                : OpenItemSamples.Answer(OpenItemSamples.Notes(false, OpenItemSamples.Note(Guid.NewGuid(), topic: Token + " wrote"))));

        var list = await ReadAsync(bed);

        list.GetProperty("open").EnumerateArray().Count(item => item.GetProperty("source").GetString() == "Auditus").ShouldBe(2);
        list.GetProperty("names").GetProperty(Token).GetString().ShouldBeEmpty();
    }

    [Test]
    public async Task Dictor_is_always_asked_the_same_fixed_question_whatever_was_read_before()
    {
        await using var bed = await StartAsync();
        await using var auditus = await PairedAuditus.PairAsync(bed, Auditus);

        await ReadAsync(bed);
        await LaterAsync(bed);
        await LaterAsync(bed);

        var toDictor = _calls.Where(call => call.Name is not ("list_notes" or "get_note")).ToList();
        toDictor.Select(call => call.Name).ShouldBe(["list_drafts", "list_drafts", "list_drafts"]);
        toDictor.ShouldAllBe(call => JsonSerializer.Serialize(call.Arguments, JsonSerializerOptions.Default) == "{\"state\":\"all\",\"limit\":50}");
    }

    [Test]
    public async Task An_answer_that_is_no_list_is_asked_for_once_and_counts_as_not_read()
    {
        await using var bed = await StartAsync();
        await using var auditus = await PairedAuditus.PairAsync(bed, request =>
        {
            _calls.Add(request);
            return FakeAppPeer.Text("no list");
        });

        (await ReadAsync(bed)).GetProperty("sources")[1].GetProperty("state").GetString().ShouldBe("NotReached");

        _calls.Count(call => call.Name == "list_notes").ShouldBe(1);
    }

    [Test]
    public async Task An_app_that_is_away_strikes_nothing_and_keeps_the_time_of_its_lines()
    {
        await using var bed = await StartAsync();
        await ReadAsync(bed);
        _orderDraft = "Released";
        bed.Peer!.CallStatus = (int)HttpStatusCode.InternalServerError;

        var away = await LaterAsync(bed);

        away.GetProperty("open").GetArrayLength().ShouldBe(1);
        var dictor = away.GetProperty("sources")[0];
        dictor.GetProperty("state").GetString().ShouldBe("NotReached");
        dictor.GetProperty("readUtc").ValueKind.ShouldBe(JsonValueKind.String);
        away.GetProperty("sources")[1].GetProperty("state").GetString().ShouldBe("NotConnected");

        bed.Peer.CallStatus = null;
        (await LaterAsync(bed)).GetProperty("open").GetArrayLength().ShouldBe(0);
    }

    [Test]
    public async Task The_owner_ticks_off_puts_away_and_undoes_and_nothing_is_called_in_the_app()
    {
        await using var bed = await StartAsync();
        var id = (await ReadAsync(bed)).GetProperty("open")[0].GetProperty("id").GetGuid();
        var calls = _calls.Count;

        var done = await DecidedAsync(bed, id, "Done");
        done.GetProperty("open").GetArrayLength().ShouldBe(0);
        (done.GetProperty("finishedCount").GetInt32(), done.GetProperty("finishedByOwnerCount").GetInt32()).ShouldBe((1, 1));
        (await DecidedAsync(bed, id, "Undo")).GetProperty("open").GetArrayLength().ShouldBe(1);
        (await DecidedAsync(bed, id, "NotNeeded")).GetProperty("finishedCount").GetInt32().ShouldBe(0);

        _calls.Count.ShouldBe(calls);
        (await DecideAsync(bed, id, "Done")).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await DecideAsync(bed, Guid.NewGuid(), "Done")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await DecideAsync(bed, id, "Sideways")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await DecideAsync(bed, id, "7")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [TestCase("Confirm", "list_drafts", 0)]
    [TestCase("Off", "list_drafts", 0)]
    [TestCase("Confirm", "list_notes", 1)]
    [TestCase("Off", "list_notes", 1)]
    public async Task A_list_that_may_not_run_without_asking_is_not_called(string policy, string listTool, int source)
    {
        await using var bed = await StartAsync();
        await using var auditus = await PairedAuditus.PairAsync(bed, Auditus);
        var connections = JsonDocument.Parse(await bed.Client.GetStringAsync("/api/mcp-client/connections")).RootElement;
        var connectionId = connections.EnumerateArray()
            .Single(connection => (connection.GetProperty("key").GetString() == OrchestrationTestBed.ConnectionKey) == (source == 0)).GetProperty("id").GetGuid();
        var tool = JsonDocument.Parse(await bed.Client.GetStringAsync($"/api/mcp-client/connections/{connectionId}/tools")).RootElement
            .EnumerateArray().Single(candidate => candidate.GetProperty("name").GetString() == listTool);
        (await bed.Client.PutAsJsonAsync(
            $"/api/mcp-client/tools/{tool.GetProperty("id").GetGuid()}/policy",
            new { policy, fingerprint = tool.GetProperty("seenFingerprint").GetString() })).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var list = await ReadAsync(bed);

        list.GetProperty("sources")[source].GetProperty("state").GetString().ShouldBe("NotAllowed");
        _calls.ShouldNotContain(call => call.Name == listTool);
    }

    [Test]
    public async Task Auditus_over_a_connection_that_may_pass_things_on_is_not_called()
    {
        await using var bed = await StartAsync();
        await using var auditus = await PairedAuditus.PairAsync(bed, Auditus);
        await using (var context = TestDatabase.CreateContext())
        {
            await context.Database.ExecuteSqlAsync($"UPDATE mcp_client_connection SET reaches_outside = {true}");
        }

        var list = await ReadAsync(bed);

        list.GetProperty("sources").EnumerateArray().Select(source => source.GetProperty("state").GetString()).ShouldBe(["Read", "NotAllowed"]);
        _calls.Select(call => call.Name).ShouldBe(["list_drafts"]);
    }

    [Test]
    public async Task Without_any_app_the_list_is_empty_and_says_so()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);

        var list = await ReadAsync(bed);

        list.GetProperty("open").GetArrayLength().ShouldBe(0);
        list.GetProperty("sources").EnumerateArray().Select(source => source.GetProperty("state").GetString()).ShouldBe(["NotConnected", "NotConnected"]);
    }

    [Test]
    public async Task Only_the_signed_in_owner_reads_or_changes_the_list()
    {
        await using var bed = await StartAsync();
        var id = (await ReadAsync(bed)).GetProperty("open")[0].GetProperty("id").GetGuid();
        using var stranger = bed.Factory.CreateGuardedClient();
        (await stranger.GetAsync(ListPath)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await stranger.PostAsJsonAsync($"{ListPath}/{id}/decision", new { decision = "Done" })).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        using var unguarded = await bed.SignedInClientWithoutGuardHeaderAsync();
        (await unguarded.PostAsJsonAsync($"{ListPath}/{id}/decision", new { decision = "Done" })).IsSuccessStatusCode.ShouldBeFalse();
        await using (var context = TestDatabase.CreateContext())
        {
            await context.Database.ExecuteSqlAsync($"UPDATE owner_session SET recovery_restricted = {true}");
        }

        var restricted = await bed.Client.GetAsync(ListPath);

        restricted.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await DecideAsync(bed, id, "Done")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    private async Task<OrchestrationTestBed> StartAsync(Action<IServiceCollection>? services = null)
    {
        var bed = await OrchestrationTestBed.StartAsync(reachesOutside: true, services: collection =>
        {
            collection.AddSingleton(new OpenItemReadCache(_clock));
            services?.Invoke(collection);
        });
        bed.Peer!.OnCall = Dictor;
        return bed;
    }

    private CallToolResult Dictor(CallToolRequestParams request)
    {
        _calls.Add(request);
        return OpenItemSamples.Answer(new JsonArray(OpenItemSamples.Order(_order, "Open", _orderDraft, "Offer " + Sentinel)));
    }

    private CallToolResult Auditus(CallToolRequestParams request)
    {
        _calls.Add(request);
        if (_noteGone && request.Name == "get_note")
        {
            return FakeAppPeer.Text("not found");
        }

        var note = OpenItemSamples.Note(
            _note, _noteState, Token + " " + Sentinel, DateTime.UtcNow.AddDays(5).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture));
        var answer = OpenItemSamples.Answer(
            request.Name == "get_note" ? note : _noteListed ? OpenItemSamples.Notes(false, note) : OpenItemSamples.Notes(false));
        answer.Meta = new JsonObject { [McpClientReadableNames.MetaKey] = new JsonObject { [Token] = Name } };
        return answer;
    }

    private Task<JsonElement> LaterAsync(OrchestrationTestBed bed)
    {
        _clock.Now += TimeSpan.FromMinutes(2);
        return ReadAsync(bed);
    }

    private static async Task<Guid> AskedAsync(OrchestrationTestBed bed, string message, Guid? continued = null)
    {
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text("Fine."));
        var id = (await bed.RunAsync(message, continued)).GetProperty("id").GetGuid();
        await bed.MemorySettledAsync(id);
        return id;
    }

    private static async Task<JsonElement> ReadAsync(OrchestrationTestBed bed) =>
        JsonDocument.Parse(await bed.Client.GetStringAsync(ListPath)).RootElement.Clone();

    private static Task<HttpResponseMessage> DecideAsync(OrchestrationTestBed bed, Guid id, string decision) =>
        bed.Client.PostAsJsonAsync($"{ListPath}/{id}/decision", new { decision });

    private static async Task<JsonElement> DecidedAsync(OrchestrationTestBed bed, Guid id, string decision)
    {
        var response = await DecideAsync(bed, id, decision);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.Clone();
    }
}
