// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using CogiArt.Common.Api.Llm.Providers;
using CogiArt.Ratio.Api.Application.Orchestration;
using Shouldly;

namespace CogiArt.Ratio.Tests.Orchestration;

/// <summary>
/// The next run is told that something is missing when tool results never reached the history (the run stopped after its tool calls)
/// or were not stored over a restart, and only then.
/// </summary>
[TestFixture]
[NonParallelizable]
public class MissingResultsNoticeApiTests
{
    private static readonly TimeSpan HangGuard = TimeSpan.FromSeconds(20);
    private static readonly string ListKey = OrchestrationTestBed.Key(FakeAppPeer.ListTool);

    [Test]
    public async Task A_run_stopped_by_its_token_budget_after_a_tool_call_is_told_as_cut()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(new Dictionary<string, string?> { ["Orchestration:MaxRunTokens"] = "5000" });
        bed.Peer!.OnCall = _ => FakeAppPeer.Text(new string('z', 30_000));
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(ListKey));

        var stopped = await bed.RunAsync("List them");

        stopped.GetProperty("stopReason").GetString().ShouldBe(nameof(OrchestrationStopReason.TokenBudget));
        await ShouldBeToldAsync(bed, stopped, told: true);
    }

    [Test]
    public async Task A_run_cancelled_during_a_tool_call_is_told_as_cut()
    {
        using var called = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        await using var bed = await OrchestrationTestBed.StartAsync();
        bed.Peer!.OnCall = _ =>
        {
            called.Set();
            release.Wait(HangGuard);
            return FakeAppPeer.Text("late");
        };
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(ListKey));
        var started = await bed.StartRunAsync("List them");
        called.Wait(HangGuard).ShouldBeTrue();

        (await bed.CancelAsync(started.GetProperty("id").GetGuid())).EnsureSuccessStatusCode();
        release.Set();
        var stopped = await bed.SettledAsync(started);

        stopped.GetProperty("stopReason").GetString().ShouldBe(nameof(OrchestrationStopReason.Cancelled));
        await ShouldBeToldAsync(bed, stopped, told: true);
    }

    [Test]
    public async Task A_run_whose_model_failed_after_a_tool_call_is_told_as_cut()
    {
        await using var bed = await OrchestrationTestBed.StartAsync();
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(ListKey));
        bed.Llm.Steps.Enqueue(_ => new LLMProviderResponse { Success = false });

        var stopped = await bed.RunAsync("List them");

        stopped.GetProperty("stopReason").GetString().ShouldBe(nameof(OrchestrationStopReason.ModelFailed));
        await ShouldBeToldAsync(bed, stopped, told: true);
    }

    [Test]
    public async Task A_complete_run_with_a_tool_call_is_not_told_as_cut()
    {
        await using var bed = await OrchestrationTestBed.StartAsync();
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(ListKey));

        await ShouldBeToldAsync(bed, await bed.RunAsync("List them"), told: false);
    }

    [TestCase(true, false, true)]
    [TestCase(true, true, true)]
    [TestCase(false, true, false)]
    public async Task After_a_restart_a_conversation_with_tool_calls_is_told_as_cut(bool toolCall, bool laterRun, bool told)
    {
        await using var bed = await OrchestrationTestBed.StartAsync();
        if (toolCall)
        {
            bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(ListKey));
        }

        var run = await bed.RunAsync("List them");
        if (laterRun)
        {
            run = await bed.RunAsync("Thanks", run.GetProperty("id").GetGuid());
        }

        await bed.RestartAsync();

        await ShouldBeToldAsync(bed, run, told);
    }

    [Test]
    public async Task After_a_restart_a_declined_write_counts_as_a_tool_call()
    {
        await using var bed = await OrchestrationTestBed.StartAsync();
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(OrchestrationTestBed.Key(FakeAppPeer.CreateDraftTool), new { text = "x" }));
        var waiting = await bed.RunAsync("Draft");
        var run = await bed.DecideAndSettleAsync(
            waiting.GetProperty("id").GetGuid(), waiting.GetProperty("pending")[0].GetProperty("id").GetGuid(), "Decline");

        await bed.RestartAsync();

        await ShouldBeToldAsync(bed, run, told: true);
    }

    private static async Task ShouldBeToldAsync(OrchestrationTestBed bed, JsonElement previous, bool told)
    {
        await bed.RunAsync("And now?", previous.GetProperty("id").GetGuid());

        bed.Llm.Requests[^1].SystemPrompt.Contains(OrchestrationTexts.HistoryCutNote, StringComparison.Ordinal).ShouldBe(told);
    }
}
