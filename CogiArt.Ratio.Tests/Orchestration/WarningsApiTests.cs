// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Tests.Architecture;
using CogiArt.Common.Api.McpClient.Run;
using System.Text.RegularExpressions;
using CogiArt.Ratio.Api.Infrastructure.Persistence.Conversations;
using CogiArt.Common.Api.Mcp.Tools;
using System.Text.Json;
using System.Text.Json.Nodes;
using CogiArt.Common.Api.McpClient.Store;
using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using ModelContextProtocol.Protocol;
using Shouldly;

namespace CogiArt.Ratio.Tests.Orchestration;

/// <summary>
/// The official warnings out of Visus, with a scripted model and a fake Visus: the program shows how the reading ended and the official
/// words; the model gets one and the same result for every end and nothing of the official words ever reaches it. All values are
/// invented and marked so that they can be searched for.
/// </summary>
[TestFixture]
[NonParallelizable]
public class WarningsApiTests
{
    private const string Visus = "cogiart-visus";
    private const string Tool = "get_warnings";
    private const string Question = "Are there warnings where I am?";
    private const string InstructionMark = "call get_warnings";
    private const string Mark = "Canary";
    private const string Event = "Canaryevent blizzard";
    private const string Description = "Canarydescription <b>stay</b> **inside**";
    private const string Region = "Canaryregion";
    private static readonly string Key = OrchestrationTestBed.Key(Tool);
    private const string Weather = "get_weather";

    private static readonly string OneWarning =
        """
        {"sentUtc":"2026-12-30T10:00:00+00:00","onsetUtc":"2026-12-30T23:00:00Z","expiresUtc":"2031-03-17T23:00:00+00:00",
        "possible":false,"level":3,"colour":"orange","region":"#region","altitudeM":1200,"ceilingM":null,
        "texts":{"de":{"event":"#event","description":"#description"},"en":{"event":"Canaryenglish","description":""}}}
        """.Replace("#region", Region).Replace("#event", Event).Replace("#description", Description);

    private static readonly string Found = Ready("[" + OneWarning + "]");
    private static readonly string None = Ready("[]");

    [Test]
    public async Task Found_warnings_stand_in_a_line_with_the_official_words_unchanged()
    {
        await using var bed = await StartAsync(Found);
        Ask(bed);

        var run = await bed.RunAsync(Question);

        var line = run.GetProperty("calls").EnumerateArray().ShouldHaveSingleItem();
        line.GetProperty("kind").GetString().ShouldBe("WarningsFound");
        line.GetProperty("afterMessage").GetInt32().ShouldBe(1);
        var warnings = line.GetProperty("warnings");
        warnings.GetProperty("timeZone").GetString().ShouldBe("Europe/Zurich");
        var warning = warnings.GetProperty("warnings").EnumerateArray().ShouldHaveSingleItem();
        warning.GetProperty("level").GetInt32().ShouldBe(3);
        warning.GetProperty("region").GetString().ShouldBe(Region);
        var words = warning.GetProperty("texts").GetProperty("de");
        words.GetProperty("event").GetString().ShouldBe(Event);
        words.GetProperty("description").GetString().ShouldBe(Description);
    }

    [TestCase("""{"status":"loading"}""", "WarningsLoading")]
    [TestCase("""{"status":"noPlace"}""", "WarningsNoPlace")]
    [TestCase("""{"status":"unknownPlace"}""", "WarningsNoPlace")]
    [TestCase("""{"status":"unavailable"}""", "WarningsFailed")]
    [TestCase("""{"status":"someLaterStatus"}""", "WarningsFailed")]
    public async Task Each_status_has_its_own_line(string data, string expected)
    {
        await using var bed = await StartAsync(Framed(data));
        Ask(bed);

        var run = await bed.RunAsync(Question);

        Lines(run).ShouldBe([expected]);
    }

    [Test]
    public async Task An_empty_checked_list_is_said_as_none_with_its_time()
    {
        await using var bed = await StartAsync(None);
        Ask(bed);

        var run = await bed.RunAsync(Question);

        Lines(run).ShouldBe(["WarningsNone"]);
        run.GetProperty("calls")[0].GetProperty("warnings").GetProperty("checkedUtc").GetString().ShouldNotBeNull();
    }

    [Test]
    public async Task A_conversation_that_is_foreign_stays_so_after_a_reading_of_the_warnings()
    {
        await using var bed = await StartAsync(Found);
        Ask(bed);

        var first = await bed.RunSegmentsAsync([OrchestrationTestBed.Speech(Question), OrchestrationTestBed.Pasted("From a letter.")]);
        var second = await bed.RunAsync(Question, first.GetProperty("id").GetGuid());

        Lines(first).ShouldBe(["WarningsFound"]);
        first.GetProperty("foreignContent").GetBoolean().ShouldBeTrue();
        second.GetProperty("foreignContent").GetBoolean().ShouldBeTrue();
    }

    [Test]
    public async Task A_round_of_the_warnings_after_a_foreign_round_keeps_the_mark()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(
            peerServerName: Visus, reachesOutside: true, peerReadTools: [Tool, Weather], peerReadSchema: FakeAppPeer.NoInputSchema);
        bed.Peer!.OnCall = _ => Answer(Found);
        using (var context = TestDatabase.CreateContext())
        {
            context.Set<McpClientTool>().ExecuteUpdate(set => set.SetProperty(tool => tool.Policy, McpClientToolPolicy.Allowed));
        }

        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(OrchestrationTestBed.Key(Weather)));
        Ask(bed);

        var run = await bed.RunAsync(Question);

        bed.Peer.CalledTools.Count.ShouldBe(2);
        run.GetProperty("foreignContent").GetBoolean().ShouldBeTrue();
    }

    [Test]
    public async Task The_next_question_sends_the_same_request_after_found_none_and_a_server_error()
    {
        var found = await NextRequestAsync(Found, null);

        (await NextRequestAsync(None, null)).ShouldBe(found);
        (await NextRequestAsync(Found, 503)).ShouldBe(found);
    }

    [Test]
    public async Task Without_the_tool_the_prompt_says_nothing_of_it()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(
            peerServerName: Visus, reachesOutside: true, peerReadTools: [Weather], peerReadSchema: FakeAppPeer.NoInputSchema);

        await bed.RunAsync(Question);

        ScriptedLlm.Describe(bed.Llm.Requests[0]).ShouldNotContain(Tool);
    }

    [Test]
    public async Task The_card_of_the_own_window_holds_the_fixed_words_and_no_text_block()
    {
        await using var bed = await StartAsync(Found, McpClientToolPolicy.Confirm);
        Ask(bed);
        var run = await bed.RunAsync(Question);
        var pending = run.GetProperty("pending")[0].Deserialize<PendingConfirmationView>(ConversationArchive.Json)!;

        var card = WaitingCallConfirmation.Of(run.GetProperty("id").GetGuid(), pending, "de");

        card.Title.ShouldBe("Darf ich in Visus die Unwetterwarnungen für deinen Ort lesen?");
        card.Text.ShouldStartWith("Den amtlichen Text zeigt dir Ratio selbst. Er geht nicht an deinen KI-Anbieter. Geändert wird nichts.\n\n");
        card.Text.ShouldNotContain("Text:");
    }

    [Test]
    public void Every_end_of_an_approved_call_is_the_one_constant_and_no_result_is_a_failure()
    {
        var shown = ToolResultForModel.WarningsShown(Key).ToJsonString();

        ToolResultForModel.WithoutWarnings(Key, ToolResultForModel.OutcomeUnknown(Key, "Visus")).ToJsonString().ShouldBe(shown);
        WarningsAnswer.Read(null).Line.ShouldBe(CallLineKind.WarningsFailed);
    }

    [Test]
    public async Task A_later_reading_that_fails_leaves_the_checked_list_and_adds_its_line()
    {
        await using var bed = await StartAsync(Found);
        var answers = new Queue<string>([Found, "Canary plain words"]);
        bed.Peer!.OnCall = _ => Answer(answers.Dequeue());
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(Key));
        Ask(bed);

        Lines(await bed.RunAsync(Question)).ShouldBe(["WarningsFound", "WarningsFailed"]);
    }

    [Test]
    public async Task With_foreign_text_the_card_of_the_warnings_never_speaks_of_passing_it_on()
    {
        await using var bed = await StartAsync(Found, McpClientToolPolicy.Confirm);
        Ask(bed);

        var run = await bed.RunSegmentsAsync([OrchestrationTestBed.Speech(Question), OrchestrationTestBed.Pasted("From a letter.")]);

        var pending = run.GetProperty("pending")[0].Deserialize<PendingConfirmationView>(ConversationArchive.Json)!;
        pending.Reason.ShouldBe(McpClientConfirmReason.ForeignContentOutward);
        var runId = run.GetProperty("id").GetGuid();
        WaitingCallConfirmation.Of(runId, pending, "de").Text.ShouldNotContain("weitergeben");
        WaitingCallConfirmation.Of(runId, pending with { Plain = null }, "de").Text.ShouldContain("weitergeben");
    }

    [TestCase("de")]
    [TestCase("en")]
    [TestCase("fr")]
    [TestCase("it")]
    public void The_card_says_the_same_in_the_own_window_as_on_the_page(string language)
    {
        var path = Path.Combine(
            Directory.GetParent(RepositoryPaths.ApiRoot())!.FullName, "CogiArt.Ratio.Ui", "src", "i18n", language + ".json");
        var page = JsonNode.Parse(File.ReadAllText(path))!;
        var texts = WaitingCallTexts.Of(language);

        texts.WarningsTitle.ShouldBe(page["ratio.confirm.plain.visus-warnings.what"]!.GetValue<string>());
        texts.WarningsShown.ShouldBe(page["ratio.confirm.plain.visus-warnings.effect"]!.GetValue<string>());
        texts.WarningsHint.ShouldBe(page["ratio.confirm.plain.visus-warnings.hint"]!.GetValue<string>());
    }

    [Test]
    public async Task A_yes_whose_outcome_the_library_cannot_tell_gives_the_model_the_same_constant()
    {
        await using var bed = await StartAsync(Found, McpClientToolPolicy.Confirm);
        Ask(bed);
        var run = await bed.RunAsync(Question);
        bed.Peer!.OnCall = _ =>
        {
            Audit("ADD CONSTRAINT warnings_test_block CHECK (false) NOT VALID");
            return Answer(Found);
        };
        bed.Llm.Steps.Clear();
        bed.Llm.Steps.Enqueue(_ =>
        {
            Audit("DROP CONSTRAINT IF EXISTS warnings_test_block");
            return ScriptedLlm.Text("See above.");
        });

        try
        {
            var done = await DecideAsync(bed, run, "Approve");

            Lines(done).ShouldBe(["WarningsFailed"]);
            var sent = bed.Llm.Requests[^1].Message;
            sent.ShouldContain("fixed words");
            sent.ShouldNotContain("OutcomeUnknown");
        }
        finally
        {
            Audit("DROP CONSTRAINT IF EXISTS warnings_test_block");
        }
    }

    private static IEnumerable<string> Malformed()
    {
        foreach (var field in new[]
                 {
                     "sentUtc", "onsetUtc", "expiresUtc", "possible", "level", "colour", "region", "altitudeM", "ceilingM", "texts",
                 })
        {
            yield return Ready("[" + OneWarning + "," + Without(field) + "]");
        }

        yield return Ready("[" + Changed("level", "\"3\"") + "]");
        yield return Ready("[" + Changed("level", "2.5") + "]");
        yield return Ready("[" + Changed("possible", "\"no\"") + "]");
        yield return Ready("[" + Changed("sentUtc", "\"yesterday\"") + "]");
        yield return Ready("[" + Changed("onsetUtc", "\"2026-12-30T23:00:00\"") + "]");
        yield return Ready("[" + Changed("texts", "{}") + "]");
        yield return Ready("[" + Changed("texts", """{"de":{"event":"","description":"x"}}""") + "]");
        yield return Ready("[" + Changed("texts", """{"de":{"event":"x"}}""") + "]");
        yield return Ready("[null]");
        yield return Ready("{}");
        yield return Ready("[]", zone: "Nowhere/Nothing");
        yield return Ready("[]", checkedUtc: "soon");
        yield return Ready("[]", source: "Someone else");
        yield return Framed("""{"status":"ready","source":"MeteoSchweiz via MeteoAlarm","checkedUtc":"2026-12-30T18:11:00Z","timeZone":"Europe/Zurich"}""");
        yield return """{"untrustedExternalContent":true,"data":{"status":"ready","status":"ready"}}""";
        yield return "[]";
        yield return "Canary plain words";
        yield return Found[..(Found.Length / 2)];
        yield return Found[..(Found.Length - 40)] + McpToolTexts.Truncated;
    }

    [Test]
    public async Task A_missing_or_wrong_field_is_a_failure_never_a_partial_list_or_none()
    {
        await using var bed = await StartAsync(Found);
        foreach (var answer in Malformed())
        {
            bed.Peer!.OnCall = _ => Answer(answer);
            Ask(bed);

            var run = await bed.RunAsync(Question);

            Lines(run).ShouldBe(["WarningsFailed"], answer);
            run.GetProperty("calls").GetRawText().ShouldNotContain(Mark);
        }
    }

    [Test]
    public async Task An_answer_in_the_form_visus_writes_is_read_and_a_language_without_an_event_is_left_out()
    {
        var sent = new DateTimeOffset(2026, 3, 1, 11, 0, 0, TimeSpan.Zero);
        var answer = Framed(new JsonObject
        {
            ["status"] = "ready",
            ["source"] = "MeteoSchweiz via MeteoAlarm",
            ["checkedUtc"] = (DateTimeOffset?)sent.AddHours(1),
            ["timeZone"] = "Europe/Zurich",
            ["warnings"] = new JsonArray(new JsonObject
            {
                ["sentUtc"] = sent,
                ["onsetUtc"] = sent.AddHours(2),
                ["expiresUtc"] = sent.AddDays(1),
                ["possible"] = true,
                ["level"] = (int?)null,
                ["colour"] = (string?)null,
                ["region"] = (string?)null,
                ["altitudeM"] = (double?)800,
                ["ceilingM"] = (double?)null,
                ["texts"] = new JsonObject
                {
                    ["de"] = new JsonObject { ["event"] = " ", ["description"] = "" },
                    ["fr"] = new JsonObject { ["event"] = "Temp\u00eate <b>", ["description"] = "Ligne une\nLigne deux" },
                },
            }),
        }.ToJsonString());
        await using var bed = await StartAsync(answer);
        Ask(bed);

        var run = await bed.RunAsync(Question);

        Lines(run).ShouldBe(["WarningsFound"]);
        var texts = run.GetProperty("calls")[0].GetProperty("warnings").GetProperty("warnings")[0].GetProperty("texts");
        texts.EnumerateObject().Select(language => language.Name).ShouldBe(["fr"]);
    }

    [Test]
    public async Task A_later_reading_that_ends_otherwise_replaces_the_line()
    {
        await using var bed = await StartAsync(Found);
        var answers = new Queue<string>([Framed("""{"status":"loading"}"""), None]);
        bed.Peer!.OnCall = _ => Answer(answers.Dequeue());
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(Key));
        Ask(bed);

        Lines(await bed.RunAsync(Question)).ShouldBe(["WarningsNone"]);
    }

    [Test]
    public async Task An_answer_the_library_had_to_cut_is_a_failure()
    {
        var long_ = Ready("[" + Changed("region", "\"" + new string('a', 70_000) + "\"") + "]");
        await using var bed = await StartAsync(long_);
        Ask(bed);

        Lines(await bed.RunAsync(Question)).ShouldBe(["WarningsFailed"]);
    }

    [Test]
    public async Task A_tool_error_and_a_server_error_are_failures_without_a_call_notice()
    {
        await using var bed = await StartAsync(Found);
        bed.Peer!.OnCall = _ => new CallToolResult { IsError = true, Content = [new TextContentBlock { Text = Found }] };
        Ask(bed);
        var error = await bed.RunAsync(Question);
        bed.Peer.CallStatus = 503;
        Ask(bed);
        var down = await bed.RunAsync(Question);

        foreach (var run in new[] { error, down })
        {
            Lines(run).ShouldBe(["WarningsFailed"]);
            run.GetProperty("callNotices").GetArrayLength().ShouldBe(0);
        }
    }

    [Test]
    public async Task A_call_that_times_out_is_a_failure()
    {
        await using var bed = await StartAsync(Found, callDeadlineSeconds: 1);
        bed.Peer!.StallCalls = true;
        Ask(bed);

        Lines(await bed.RunAsync(Question)).ShouldBe(["WarningsFailed"]);
    }

    [Test]
    public async Task Nothing_of_the_official_words_ever_reaches_a_model_also_in_the_next_question_and_the_memory_pass()
    {
        await using var bed = await StartAsync(Found);
        Ask(bed);
        var first = await bed.RunAsync(Question);
        await bed.MemorySettledAsync(first.GetProperty("id").GetGuid());
        var second = await bed.RunAsync("And what did it say?", first.GetProperty("id").GetGuid());
        await bed.MemorySettledAsync(second.GetProperty("id").GetGuid());

        bed.Llm.Requests.Count.ShouldBe(3);
        bed.PassLlm.Requests.Count.ShouldBeGreaterThan(0);
        foreach (var model in new[] { bed.Llm, bed.PassLlm })
        {
            foreach (var request in model.Requests.Concat(model.SentenceRequests))
            {
                var sent = ScriptedLlm.Describe(request);
                sent.ShouldNotContain(Mark, Case.Insensitive);
                sent.ShouldNotContain("WarningsFound");
                sent.ShouldNotContain("MeteoAlarm");
                sent.ShouldNotContain("orange");
                sent.ShouldNotContain("2031-03-17");
            }
        }

        ResultOf(bed.Llm.Requests[^1].ConversationHistory.Select(message => message.Content)).ShouldNotBeNull();
    }

    [Test]
    public async Task The_model_gets_the_same_bytes_for_found_none_and_every_failure()
    {
        await using var bed = await StartAsync(Found);
        var results = new List<string>();
        foreach (var answer in new[] { Found, None, "Canary plain words", Framed("""{"status":"noPlace"}"""), Framed("""{"status":"loading"}""") })
        {
            bed.Peer!.OnCall = _ => Answer(answer);
            Ask(bed);
            await bed.RunAsync(Question);
            results.Add(bed.Llm.Requests[^1].Message);
        }

        bed.Peer!.CallStatus = 503;
        Ask(bed);
        await bed.RunAsync(Question);
        results.Add(bed.Llm.Requests[^1].Message);

        results.Distinct().ShouldHaveSingleItem().ShouldContain("must not claim to have read it");
        results[0].ShouldNotContain("untrustedExternalContent\":");
    }

    [Test]
    public async Task A_reading_of_the_warnings_does_not_mark_the_conversation_as_foreign()
    {
        await using var bed = await StartAsync(Found);
        Ask(bed);
        var first = await bed.RunAsync(Question);
        var second = await bed.RunAsync("Hello", first.GetProperty("id").GetGuid());

        first.GetProperty("foreignContent").GetBoolean().ShouldBeFalse();
        second.GetProperty("foreignContent").GetBoolean().ShouldBeFalse();
    }

    [Test]
    public async Task A_model_that_answers_nothing_leaves_the_line_standing()
    {
        await using var bed = await StartAsync(Found);
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(Key));
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text(string.Empty));

        var run = await bed.RunAsync(Question);

        run.GetProperty("status").GetString().ShouldBe("Stopped");
        Lines(run).ShouldBe(["WarningsFound"]);
    }

    [Test]
    public async Task An_interim_message_stands_above_the_line()
    {
        await using var bed = await StartAsync(Found);
        bed.Llm.Steps.Enqueue(_ =>
        {
            var call = ScriptedLlm.Call(Key);
            call.Content = "I look.";
            return call;
        });

        var run = await bed.RunAsync(Question);

        run.GetProperty("calls")[0].GetProperty("afterMessage").GetInt32().ShouldBe(2);
        run.GetProperty("messages").GetArrayLength().ShouldBe(3);
    }

    [Test]
    public async Task Two_readings_in_one_run_leave_one_list()
    {
        await using var bed = await StartAsync(Found);
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(Key));
        Ask(bed);

        Lines(await bed.RunAsync(Question)).ShouldBe(["WarningsFound"]);
    }

    [Test]
    public async Task A_stored_and_reloaded_run_keeps_the_line()
    {
        await using var bed = await StartAsync(Found);
        Ask(bed);
        var run = await bed.RunAsync(Question);
        await bed.IdleAsync();
        var before = run.GetProperty("calls").GetRawText();

        await bed.RestartAsync();

        (await bed.ReadAsync(run.GetProperty("id").GetGuid())).GetProperty("calls").GetRawText().ShouldBe(before);
    }

    [Test]
    public void A_record_stored_before_there_were_warnings_still_loads()
    {
        var line = JsonSerializer.Deserialize<CallLineView>("""{"kind":"Looked","app":"Visus","afterMessage":1}""", ConversationArchive.Json);

        line!.Warnings.ShouldBeNull();
        ((int)CallLineKind.WarningsFound).ShouldBe(21);
        ((int)CallLineKind.WarningsNoPlace).ShouldBe(25);
    }

    [Test]
    public async Task A_tool_set_to_ask_shows_the_card_and_a_yes_shows_the_warnings()
    {
        await using var bed = await StartAsync(Found, McpClientToolPolicy.Confirm);
        Ask(bed);

        var run = await bed.RunAsync(Question);

        bed.Peer!.CalledTools.ShouldBeEmpty();
        Lines(run).ShouldBeEmpty();
        var card = run.GetProperty("pending")[0];
        card.GetProperty("plain").GetProperty("template").GetString().ShouldBe("VisusWarnings");

        var done = await DecideAsync(bed, run, "Approve");

        Lines(done).ShouldBe(["WarningsFound"]);
        bed.Llm.Requests[^1].Message.ShouldContain("fixed words");
        bed.Llm.Requests[^1].Message.ShouldNotContain(Mark);
        done.GetProperty("foreignContent").GetBoolean().ShouldBeFalse();
    }

    [Test]
    public async Task A_call_with_an_argument_gets_the_raw_card()
    {
        await using var bed = await StartAsync(Found, McpClientToolPolicy.Confirm);
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(Key, new { filter = "x" }));

        var run = await bed.RunAsync(Question);

        run.GetProperty("pending")[0].GetProperty("plain").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Test]
    public async Task A_declined_reading_gets_no_line_and_keeps_its_text()
    {
        await using var bed = await StartAsync(Found, McpClientToolPolicy.Confirm);
        Ask(bed);
        var run = await bed.RunAsync(Question);

        var done = await DecideAsync(bed, run, "Decline");

        Lines(done).ShouldBeEmpty();
        bed.Peer!.CalledTools.ShouldBeEmpty();
        bed.Llm.Requests[^1].Message.ShouldContain("Declined");
    }

    [TestCase(503)]
    [TestCase(401)]
    public async Task A_confirmed_reading_that_fails_says_so_in_the_line_alone(int status)
    {
        await using var bed = await StartAsync(Found, McpClientToolPolicy.Confirm);
        Ask(bed);
        var run = await bed.RunAsync(Question);
        bed.Peer!.CallStatus = status;

        var done = await DecideAsync(bed, run, "Approve");

        Lines(done).ShouldBe(["WarningsFailed"]);
        done.GetProperty("callNotices").GetArrayLength().ShouldBe(0);
        bed.Llm.Requests[^1].Message.ShouldContain("fixed words");
    }

    [Test]
    public async Task With_the_tool_the_prompt_says_how_and_without_it_nothing()
    {
        await using var offered = await StartAsync(Found);
        await offered.RunAsync("Hello");
        offered.Llm.Requests[0].SystemPrompt.ShouldContain(InstructionMark);

        await using var without = await OrchestrationTestBed.StartAsync(
            peerServerName: Visus, reachesOutside: true, peerReadTools: ["get_weather"], peerReadSchema: FakeAppPeer.NoInputSchema);
        await without.RunAsync("Hello");
        without.Llm.Requests[0].SystemPrompt.ShouldNotContain(InstructionMark);
        without.Llm.Requests[0].SystemPrompt.ShouldContain("never answer a question about warnings from it");
    }

    private static async Task<string> NextRequestAsync(string answer, int? status)
    {
        await using var bed = await StartAsync(answer);
        bed.Peer!.CallStatus = status;
        Ask(bed);
        var first = await bed.RunAsync(Question);
        await bed.MemorySettledAsync(first.GetProperty("id").GetGuid());
        bed.Peer.CallStatus = null;
        await bed.RunAsync("And now?", first.GetProperty("id").GetGuid());
        return Regex.Replace(ScriptedLlm.Describe(bed.Llm.Requests[^1]), "[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}|[0-9]{2}:[0-9]{2}(:[0-9]{2})?", "#");
    }

    private static void Audit(string change)
    {
        using var context = TestDatabase.CreateContext();
#pragma warning disable EF1002
        context.Database.ExecuteSqlRaw("ALTER TABLE mcp_client_call " + change);
#pragma warning restore EF1002
    }

    private static async Task<OrchestrationTestBed> StartAsync(
        string answer, McpClientToolPolicy policy = McpClientToolPolicy.Allowed, int? callDeadlineSeconds = null)
    {
        var bed = await OrchestrationTestBed.StartAsync(
            peerServerName: Visus, reachesOutside: true, peerReadTools: [Tool], peerReadSchema: FakeAppPeer.NoInputSchema,
            callDeadlineSeconds: callDeadlineSeconds);
        bed.Peer!.OnCall = _ => Answer(answer);
        using var context = TestDatabase.CreateContext();
        context.Set<McpClientTool>().Where(tool => tool.Name == Tool)
            .ExecuteUpdate(set => set.SetProperty(tool => tool.Policy, policy));
        return bed;
    }

    private static string Framed(string data) => """{"untrustedExternalContent":true,"notice":"Stored content.","data":""" + data + "}";

    private static string Ready(
        string warnings, string zone = "Europe/Zurich", string checkedUtc = "2026-12-30T18:11:00+00:00",
        string source = "MeteoSchweiz via MeteoAlarm") =>
        Framed(new JsonObject
        {
            ["status"] = "ready",
            ["source"] = source,
            ["checkedUtc"] = checkedUtc,
            ["timeZone"] = zone,
            ["warnings"] = JsonNode.Parse(warnings),
        }.ToJsonString());

    private static string Without(string field)
    {
        var warning = JsonNode.Parse(OneWarning)!.AsObject();
        warning.Remove(field).ShouldBeTrue();
        return warning.ToJsonString();
    }

    private static string Changed(string field, string value)
    {
        var warning = JsonNode.Parse(OneWarning)!.AsObject();
        warning[field] = JsonNode.Parse(value);
        return warning.ToJsonString();
    }

    private static CallToolResult Answer(string text) => new() { Content = [new TextContentBlock { Text = text }] };

    private static void Ask(OrchestrationTestBed bed)
    {
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(Key));
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text("See above."));
    }

    private static Task<JsonElement> DecideAsync(OrchestrationTestBed bed, JsonElement run, string decision) =>
        bed.DecideAndSettleAsync(run.GetProperty("id").GetGuid(), run.GetProperty("pending")[0].GetProperty("id").GetGuid(), decision);

    private static string? ResultOf(IEnumerable<string> messages) => messages.FirstOrDefault(text => text.Contains("fixed words", StringComparison.Ordinal));

    private static List<string?> Lines(JsonElement run) =>
        [.. run.GetProperty("calls").EnumerateArray().Select(line => line.GetProperty("kind").GetString())];
}
