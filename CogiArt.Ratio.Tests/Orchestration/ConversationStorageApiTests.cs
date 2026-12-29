// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CogiArt.Common.Api.Core;
using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Shouldly;

namespace CogiArt.Ratio.Tests.Orchestration;

/// <summary>
/// Stored conversations: they come back after a restart with the origin of every part, nothing that waited runs, they are gone when
/// the days in force have passed since the last message, the owner deletes one at once, and nothing is readable without a session.
/// </summary>
[TestFixture]
[NonParallelizable]
public class ConversationStorageApiTests
{
    private const string ListPath = "/api/conversations";

    [Test]
    public async Task A_conversation_comes_back_after_a_restart_with_the_origin_of_every_part_and_goes_on()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text("Noted."));
        var run = (await bed.RunSegmentsAsync([OrchestrationTestBed.Speech("Sum this up:"), OrchestrationTestBed.Pasted("invented foreign text")])).GetProperty("id").GetGuid();

        await bed.RestartAsync();

        var back = await bed.ReadAsync(run);
        back.GetProperty("messages")[0].GetProperty("segments").EnumerateArray().Select(segment => segment.GetProperty("kind").GetString())
            .ShouldBe(["Speech", "Pasted"]);
        back.GetProperty("messages")[1].GetProperty("text").GetString().ShouldBe("Noted.");
        back.GetProperty("foreignContent").GetBoolean().ShouldBeTrue();

        bed.Llm.Steps.Enqueue(request =>
        {
            request.ConversationHistory.Count.ShouldBe(2);
            request.ConversationHistory[0].Content.ShouldContain("invented foreign text");
            request.ConversationHistory[1].Content.ShouldBe("Noted.");
            return ScriptedLlm.Text("Still here.");
        });
        var next = await bed.RunAsync("And now?", run);
        next.GetProperty("status").GetString().ShouldBe("Answered");
        next.GetProperty("foreignContent").GetBoolean().ShouldBeTrue();
    }

    [Test]
    public async Task A_run_that_waited_is_stopped_as_interrupted_and_its_consent_is_gone()
    {
        await using var bed = await OrchestrationTestBed.StartAsync();
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(OrchestrationTestBed.Key(FakeAppPeer.CreateDraftTool), new { text = "x" }));
        var waiting = await bed.RunAsync("Draft");
        var runId = waiting.GetProperty("id").GetGuid();
        var pendingId = waiting.GetProperty("pending")[0].GetProperty("id").GetGuid();

        await bed.RestartAsync();

        var back = await bed.ReadAsync(runId);
        back.GetProperty("status").GetString().ShouldBe("Stopped");
        back.GetProperty("stopReason").GetString().ShouldBe("Interrupted");
        back.GetProperty("pending").GetArrayLength().ShouldBe(0);
        (await bed.DecideAsync(runId, pendingId, "Approve")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task A_tool_result_is_never_stored()
    {
        await using var bed = await OrchestrationTestBed.StartAsync();
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(OrchestrationTestBed.Key(FakeAppPeer.CreateDraftTool), new { text = "invented-argument-7c1" }));
        var waiting = await bed.RunAsync("Draft");
        (await bed.DecideAsync(waiting.GetProperty("id").GetGuid(), waiting.GetProperty("pending")[0].GetProperty("id").GetGuid(), "Decline"))
            .StatusCode.ShouldBe(HttpStatusCode.OK);
        await bed.SettledAsync(waiting);

        await bed.RestartAsync();

        await using var context = TestDatabase.CreateContext();
        var stored = await context.Database.SqlQueryRaw<string>("SELECT data::text AS \"Value\" FROM conversation_runs").ToListAsync();
        stored.ShouldNotBeEmpty();
        stored.ShouldAllBe(data => !data.Contains("invented-argument-7c1"));
    }

    [TestCase("data - 'foreignContent'")]
    [TestCase("jsonb_set(data, '{foreignContent}', 'null')")]
    public async Task A_missing_mark_for_foreign_content_counts_as_foreign(string damaged)
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        var run = (await bed.RunAsync("Typed only")).GetProperty("id").GetGuid();
        await StoredRunsAsync(bed);
        await ExecuteAsync($"UPDATE conversation_runs SET data = {damaged.Replace("{", "{{").Replace("}", "}}")}");

        await bed.RestartAsync();

        (await bed.ReadAsync(run)).GetProperty("foreignContent").GetBoolean().ShouldBeTrue();
    }

    [Test]
    public async Task An_unreadable_run_is_left_out_and_the_rest_of_its_conversation_counts_as_foreign()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        var first = (await bed.RunAsync("First")).GetProperty("id").GetGuid();
        var second = (await bed.RunAsync("Second", first)).GetProperty("id").GetGuid();
        await StoredRunsAsync(bed);
        await ExecuteAsync($"UPDATE conversation_runs SET data = '[]' WHERE id = '{second}'");

        await bed.RestartAsync();

        (await bed.Client.GetAsync($"{OrchestrationTestBed.RunsPath}/{second}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await bed.ReadAsync(first)).GetProperty("foreignContent").GetBoolean().ShouldBeTrue();
    }

    [Test]
    public async Task A_closed_conversation_is_still_listed_and_closed_after_a_restart()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        var run = (await bed.RunAsync("Closed")).GetProperty("id").GetGuid();
        (await bed.Client.PostAsJsonAsync("/api/runs/current/close", new { runIds = new[] { run } })).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        await bed.RestartAsync();

        (await ListedAsync(bed)).ShouldHaveSingleItem().GetProperty("closed").GetBoolean().ShouldBeTrue();
        var refused = await bed.Client.PostAsJsonAsync(
            OrchestrationTestBed.RunsPath, new { segments = new[] { OrchestrationTestBed.Speech("Back to it") }, continueRunId = run });
        refused.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [TestCase(5)]
    [TestCase(365)]
    public async Task A_closed_conversation_is_gone_when_its_time_is_over(int days)
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false, services: Keeping(new FixedConversationRetention(days)));
        var run = (await bed.RunAsync("Closed")).GetProperty("id").GetGuid();
        (await bed.Client.PostAsJsonAsync("/api/runs/current/close", new { runIds = new[] { run } })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await StoredRunsAsync(bed);
        await AgeAsync(days * 24);

        await bed.RestartAsync();

        (await ListedAsync(bed)).ShouldBeEmpty();
        (await StoredAsync()).ShouldBe(0);
    }

    [TestCase(5, -1, 1)]
    [TestCase(5, 0, 0)]
    [TestCase(365, -1, 1)]
    [TestCase(365, 0, 0)]
    public async Task A_conversation_is_gone_after_the_days_in_force(int days, int hoursPast, int left)
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false, services: Keeping(new FixedConversationRetention(days)));
        await bed.RunAsync("Old");
        await StoredRunsAsync(bed);
        await AgeAsync(days * 24 + hoursPast);

        await bed.RestartAsync();

        (await ListedAsync(bed)).Count.ShouldBe(left);
        (await StoredAsync()).ShouldBe(left);
    }

    [Test]
    public async Task A_conversation_with_a_newer_message_than_its_stored_one_is_not_deleted()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        await bed.RunAsync("Fresh");
        await StoredRunsAsync(bed);
        await ExecuteAsync("UPDATE conversation_runs SET last_message_utc = now() - interval '9000 hours'");

        await bed.Factory.Services.GetRequiredService<IConversationArchive>().DeleteExpiredAsync(CancellationToken.None);

        (await StoredAsync()).ShouldBe(1);
    }

    [Test]
    public async Task The_owner_deletes_a_conversation_at_once_also_a_waiting_one()
    {
        await using var bed = await OrchestrationTestBed.StartAsync();
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(OrchestrationTestBed.Key(FakeAppPeer.CreateDraftTool), new { text = "x" }));
        var waiting = (await bed.RunAsync("Draft")).GetProperty("id").GetGuid();

        (await bed.Client.DeleteAsync($"{ListPath}/{waiting}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await ListedAsync(bed)).ShouldBeEmpty();
        (await StoredAsync()).ShouldBe(0);
        (await bed.Client.DeleteAsync($"{ListPath}/{waiting}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task Nothing_is_readable_or_deletable_after_signing_out()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        var run = (await bed.RunAsync("Hello")).GetProperty("id").GetGuid();

        (await bed.Client.PostAsync("/api/session/logout", null)).IsSuccessStatusCode.ShouldBeTrue();

        (await bed.Client.GetAsync(ListPath)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await bed.Client.GetAsync($"{OrchestrationTestBed.RunsPath}/{run}")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await bed.Client.DeleteAsync($"{ListPath}/{run}")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    private static Action<IServiceCollection> Keeping(FixedConversationRetention retention) => services =>
    {
        services.RemoveAll<IConversationRetention>();
        services.AddSingleton<IConversationRetention>(retention);
    };

    private static Task AgeAsync(int hours) =>
        ExecuteAsync($"UPDATE conversation_runs SET last_message_utc = now() - interval '{hours} hours'");

    // A run is stored after its status is already shown; stopping the server waits for that, so no save undoes what a test writes.
    private static Task StoredRunsAsync(OrchestrationTestBed bed) => bed.RestartAsync();

    private static async Task ExecuteAsync(string statement)
    {
        await using var context = TestDatabase.CreateContext();
        await context.Database.ExecuteSqlRawAsync(statement);
    }

    private static async Task<int> StoredAsync()
    {
        await using var context = TestDatabase.CreateContext();
        return (await context.Database.SqlQueryRaw<int>("SELECT count(*)::int AS \"Value\" FROM conversation_runs").ToListAsync())[0];
    }

    private static async Task<List<JsonElement>> ListedAsync(OrchestrationTestBed bed) =>
        (await bed.Client.GetFromJsonAsync<JsonElement>(ListPath)).GetProperty("conversations").EnumerateArray().ToList();
}
