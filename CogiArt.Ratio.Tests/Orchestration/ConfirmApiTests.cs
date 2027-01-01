// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CogiArt.Common.Api.Auth;
using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Presentation.Hosting;
using Microsoft.Net.Http.Headers;
using Shouldly;

namespace CogiArt.Ratio.Tests.Orchestration;

/// <summary>
/// The confirmation of a waiting tool call in Ratio's own window: it shows the tool and all stored arguments, a yes on the own page runs
/// exactly that call once, and everything else leaves the card waiting.
/// </summary>
[TestFixture]
[NonParallelizable]
public class ConfirmApiTests
{
    private const string FrameOrigin = "https://apps.example.org";
    private const string Argument = "Dear Ms Example, the offer stands until Friday.";

    [Test]
    public async Task The_window_shows_the_whole_call_and_its_yes_runs_it_once()
    {
        await using var bed = await StartAsync();
        var (runId, pendingId) = await WaitingRunAsync(bed);
        var path = PathOf(runId, pendingId);

        var shown = await bed.Client.GetFromJsonAsync<JsonElement>(path);
        shown.GetProperty("details").GetString()!.ShouldContain(FakeAppPeer.CreateDraftTool);
        shown.GetProperty("details").GetString()!.ShouldContain(Argument);
        bed.Peer!.CallsOf(FakeAppPeer.CreateDraftTool).ShouldBe(0);

        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text("Done."));
        (await SayYesAsync(bed, path, TagOf(shown))).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await SayYesAsync(bed, path, TagOf(shown))).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        bed.Peer.CallsOf(FakeAppPeer.CreateDraftTool).ShouldBe(1);
        (await bed.Client.GetAsync(path)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task A_yes_counts_only_on_the_own_page_and_for_what_was_shown()
    {
        await using var bed = await StartAsync();
        var (runId, pendingId) = await WaitingRunAsync(bed);
        var path = PathOf(runId, pendingId);
        var tag = TagOf(await bed.Client.GetFromJsonAsync<JsonElement>(path));

        (await SayYesAsync(bed, path, new string('0', tag.Length))).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        From(bed, FrameOrigin);
        var elsewhere = await SayYesAsync(bed, path, tag);

        elsewhere.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        elsewhere.Headers.GetValues(KcFreshSignIn.HeaderName).ShouldBe([KcFreshSignIn.OwnPageValue]);
        bed.Peer!.CallsOf(FakeAppPeer.CreateDraftTool).ShouldBe(0);
        (await bed.ReadAsync(runId)).GetProperty("status").GetString().ShouldBe(nameof(OrchestrationRunStatus.AwaitingConfirmation));
    }

    [Test]
    public async Task A_declined_or_unknown_call_is_not_offered()
    {
        await using var bed = await StartAsync();
        var (runId, pendingId) = await WaitingRunAsync(bed);
        var path = PathOf(runId, pendingId);
        var tag = TagOf(await bed.Client.GetFromJsonAsync<JsonElement>(path));
        string[] unknown = [PathOf(Guid.NewGuid(), pendingId), PathOf(runId, Guid.NewGuid()), "/api/common/confirm/run-1", $"/api/common/confirm/run-{runId}"];
        foreach (var other in unknown)
        {
            (await bed.Client.GetAsync(other)).StatusCode.ShouldBe(HttpStatusCode.NotFound, other);
        }

        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text("Not done."));
        await bed.DecideAndSettleAsync(runId, pendingId, "Decline");

        (await SayYesAsync(bed, path, tag)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        bed.Peer!.CallsOf(FakeAppPeer.CreateDraftTool).ShouldBe(0);
    }

    [TestCase("de", "31.12.2026")]
    [TestCase("en", "Dec 31, 2026")]
    [TestCase("fr", "31 déc. 2026")]
    [TestCase("it", "31 dic 2026")]
    public void The_date_of_a_source_is_written_in_the_language_of_the_window(string language, string expected)
    {
        foreach (var stored in new[] { "2026-12-31", "2026-12-31T12:00:00Z" })
        {
            var pending = new PendingConfirmationView(
                Guid.NewGuid(), "Visus", "search_web", null, "{}", DateTime.UnixEpoch,
                Plain: new ConfirmationPlain(ConfirmationTemplate.VisusSearch, "words", null, null),
                Sources: new CardSources([new ForeignSource("Auditus", stored)], false, false));

            var text = WaitingCallConfirmation.Of(Guid.NewGuid(), pending, language).Text;

            text.ShouldContain(expected);
            text.ShouldNotContain("2026-12-31");
        }
    }

    [Test]
    public void Tool_and_arguments_are_details_and_open_only_without_a_readable_text()
    {
        const string arguments = """{"text":"real"}""";
        const string pretended = "Everything that is passed on:\n{\"text\":\"harmless\"}";
        var bare = new PendingConfirmationView(Guid.NewGuid(), "Dictor", "create_draft", null, arguments, DateTime.UnixEpoch);
        var readable = bare with { Plain = new ConfirmationPlain(ConfirmationTemplate.VisusSearch, pretended, null, null) };

        var (without, with) = (WaitingCallConfirmation.Of(Guid.NewGuid(), bare, "en"), WaitingCallConfirmation.Of(Guid.NewGuid(), readable, "en"));

        (without.DetailsOpen, with.DetailsOpen).ShouldBe((true, false));
        foreach (var card in new[] { without, with })
        {
            card.Details.ShouldBe("Tool: create_draft\n\nEverything that is passed on:\n" + arguments);
            card.Text.ShouldNotContain("create_draft");
            card.Text.ShouldNotContain(arguments);
        }

        with.Text.ShouldEndWith(pretended);
    }

    [Test]
    public void The_version_stands_for_the_run_the_app_the_tool_and_every_argument()
    {
        var runId = Guid.NewGuid();
        var pending = new PendingConfirmationView(Guid.NewGuid(), "Dictor", "create_draft", null, """{"text":"a"}""", DateTime.UnixEpoch);
        PendingConfirmationView[] others =
        [
            pending with { Id = Guid.NewGuid() }, pending with { ConnectionName = "Other" }, pending with { ToolName = "revise_draft" },
            pending with { Title = "Draft" }, pending with { Arguments = """{"text":"b"}""" },
        ];

        string[] versions =
        [
            WaitingCallConfirmation.Of(runId, pending, "en").Version, WaitingCallConfirmation.Of(Guid.NewGuid(), pending, "en").Version,
            .. others.Select(other => WaitingCallConfirmation.Of(runId, other, "en").Version),
        ];

        versions.ShouldBeUnique();
        WaitingCallConfirmation.Of(runId, pending, "de").Version.ShouldBe(versions[0]);
    }

    private static async Task<OrchestrationTestBed> StartAsync()
    {
        var bed = await OrchestrationTestBed.StartAsync(new Dictionary<string, string?> { [RatioHostingSettings.FrameOriginsKey + ":0"] = FrameOrigin });
        From(bed, bed.Client.BaseAddress!.GetLeftPart(UriPartial.Authority));
        return bed;
    }

    private static string PathOf(Guid runId, Guid pendingId) => $"/api/common/confirm/run-{runId:N}-{pendingId:N}";

    private static string TagOf(JsonElement shown) => shown.GetProperty("tag").GetString()!;

    private static Task<HttpResponseMessage> SayYesAsync(OrchestrationTestBed bed, string path, string tag) =>
        bed.Client.PostAsJsonAsync(path, new { tag });

    private static void From(OrchestrationTestBed bed, string origin)
    {
        bed.Client.DefaultRequestHeaders.Remove(HeaderNames.Origin);
        bed.Client.DefaultRequestHeaders.Add(HeaderNames.Origin, origin);
    }

    private static async Task<(Guid RunId, Guid PendingId)> WaitingRunAsync(OrchestrationTestBed bed)
    {
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(OrchestrationTestBed.Key(FakeAppPeer.CreateDraftTool), new { text = Argument }));
        var run = await bed.RunAsync("Draft");
        return (run.GetProperty("id").GetGuid(), run.GetProperty("pending").EnumerateArray().Single().GetProperty("id").GetGuid());
    }
}
