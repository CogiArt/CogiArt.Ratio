// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Core;
using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Api.Domain.Memory;
using CogiArt.Ratio.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace CogiArt.Ratio.Tests.Orchestration;

/// <summary>
/// A session opened with a recovery code may look at a waiting confirmation card and decline it, never allow it: an approval is refused
/// before anything happens and the card keeps waiting; a decline ends the run at once (no model call, no tool call, no memory part in the
/// answer). A normal session decides as before, and the other writing run routes stay closed to a restricted session.
/// </summary>
[TestFixture]
[NonParallelizable]
public class RestrictedSessionDecisionApiTests
{
    private const string Approve = "Approve";
    private const string Decline = "Decline";
    private const string MustNotRun = "MODEL-CALLED-AFTER-A-RESTRICTED-DECLINE";
    private const int UndefinedDecision = 7;

    [TestCase(Approve)]
    [TestCase(UndefinedDecision)]
    public async Task A_restricted_session_cannot_allow_and_the_card_keeps_waiting(object decision)
    {
        await using var bed = await OrchestrationTestBed.StartAsync();
        var (runId, pendingId) = await WaitingRunAsync(bed);
        var modelCalls = bed.Llm.Requests.Count;
        await RestrictAsync(true);

        var response = await bed.Client.PostAsJsonAsync($"{OrchestrationTestBed.RunsPath}/{runId}/confirmations/{pendingId}", new { decision });

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        response.Headers.GetValues(KcRecoveryRestriction.HeaderName).ShouldBe([KcRecoveryRestriction.HeaderValue]);
        (await response.Content.ReadAsStringAsync()).ShouldBeEmpty();
        await ShouldStillWaitAsync(bed, runId, pendingId);
        bed.Peer!.CallsOf(FakeAppPeer.CreateDraftTool).ShouldBe(0);
        bed.Llm.Requests.Count.ShouldBe(modelCalls);

        await RestrictAsync(false);
        var approved = await bed.DecideAndSettleAsync(runId, pendingId, Approve);
        approved.GetProperty("status").GetString().ShouldBe(nameof(OrchestrationRunStatus.Answered));
        bed.Peer.CallsOf(FakeAppPeer.CreateDraftTool).ShouldBe(1);
    }

    [Test]
    public async Task A_decline_in_a_restricted_session_ends_the_run_without_a_further_model_or_tool_call()
    {
        await using var bed = await OrchestrationTestBed.StartAsync();
        await AddActiveItemAsync();
        var (runId, pendingId) = await WaitingRunAsync(bed);
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text(MustNotRun));
        var modelCalls = bed.Llm.Requests.Count;
        await RestrictAsync(true);

        var response = await bed.DecideAsync(runId, pendingId, Decline);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var answered = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        ShouldHaveEnded(answered);
        answered.GetProperty("memory").GetProperty("activeItems").GetArrayLength().ShouldBe(0);
        answered.GetProperty("memory").GetProperty("state").GetString().ShouldBe(nameof(RunMemoryState.None));

        using (await bed.HoldOwnerGateAsync())
        {
            ShouldHaveEnded(await bed.ReadAsync(runId));
        }

        bed.Llm.Requests.Count.ShouldBe(modelCalls);
        bed.Llm.Steps.Count.ShouldBe(1);
        bed.PassLlm.Requests.ShouldBeEmpty();
        bed.Peer!.CalledTools.ShouldBeEmpty();
        (await bed.DecideAsync(runId, pendingId, Decline)).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        await RestrictAsync(false);
        (await bed.DecideAsync(runId, pendingId, Approve)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        bed.Peer.CalledTools.ShouldBeEmpty();
    }

    [Test]
    public async Task A_decline_in_a_restricted_session_ends_a_run_with_a_second_waiting_card_too()
    {
        await using var bed = await OrchestrationTestBed.StartAsync();
        bed.Llm.Steps.Enqueue(_ => new()
        {
            Success = true,
            FunctionCalls =
            [
                .. ScriptedLlm.Call(OrchestrationTestBed.Key(FakeAppPeer.CreateDraftTool), new { text = "one" }).FunctionCalls,
                .. ScriptedLlm.Call(OrchestrationTestBed.Key(FakeAppPeer.CreateDraftTool), new { text = "two" }).FunctionCalls,
            ],
        });
        var run = await bed.RunAsync("Two drafts");
        var runId = run.GetProperty("id").GetGuid();
        var cards = run.GetProperty("pending").EnumerateArray().Select(card => card.GetProperty("id").GetGuid()).ToList();
        cards.Count.ShouldBe(2);
        await RestrictAsync(true);

        (await bed.DecideAsync(runId, cards[0], Decline)).StatusCode.ShouldBe(HttpStatusCode.OK);

        ShouldHaveEnded(await bed.ReadAsync(runId));
        await RestrictAsync(false);
        (await bed.DecideAsync(runId, cards[1], Approve)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        bed.Peer!.CalledTools.ShouldBeEmpty();
    }

    [Test]
    public async Task A_decline_in_a_normal_session_still_lets_the_model_answer()
    {
        await using var bed = await OrchestrationTestBed.StartAsync();
        var (runId, pendingId) = await WaitingRunAsync(bed);
        var modelCalls = bed.Llm.Requests.Count;

        var declined = await bed.DecideAndSettleAsync(runId, pendingId, Decline);

        declined.GetProperty("status").GetString().ShouldBe(nameof(OrchestrationRunStatus.Answered));
        bed.Llm.Requests.Count.ShouldBe(modelCalls + 1);
        bed.Peer!.CalledTools.ShouldBeEmpty();
    }

    [Test]
    public async Task The_other_writing_run_routes_stay_closed_to_a_restricted_session()
    {
        await using var bed = await OrchestrationTestBed.StartAsync();
        var (runId, pendingId) = await WaitingRunAsync(bed);
        await RestrictAsync(true);

        var refused = new[]
        {
            await bed.Client.PostAsJsonAsync(OrchestrationTestBed.RunsPath, new { segments = new[] { OrchestrationTestBed.Speech("Next") } }),
            await bed.CancelAsync(runId),
            await bed.Client.PostAsJsonAsync($"{OrchestrationTestBed.RunsPath}/current/close", new { runIds = new[] { runId } }),
            await bed.Client.GetAsync("/api/memory"),
        };

        refused.Select(response => response.StatusCode).ShouldAllBe(status => status == HttpStatusCode.Forbidden);
        await ShouldStillWaitAsync(bed, runId, pendingId);
    }

    private static void ShouldHaveEnded(JsonElement run)
    {
        run.GetProperty("status").GetString().ShouldBe(nameof(OrchestrationRunStatus.Stopped));
        run.GetProperty("stopReason").GetString().ShouldBe(nameof(OrchestrationStopReason.Cancelled));
        run.GetProperty("pending").GetArrayLength().ShouldBe(0);
    }

    private static async Task ShouldStillWaitAsync(OrchestrationTestBed bed, Guid runId, Guid pendingId)
    {
        var run = await bed.ReadAsync(runId);
        run.GetProperty("status").GetString().ShouldBe(nameof(OrchestrationRunStatus.AwaitingConfirmation));
        run.GetProperty("pending").EnumerateArray().Single().GetProperty("id").GetGuid().ShouldBe(pendingId);
    }

    private static async Task<(Guid RunId, Guid PendingId)> WaitingRunAsync(OrchestrationTestBed bed)
    {
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(OrchestrationTestBed.Key(FakeAppPeer.CreateDraftTool), new { text = "x" }));
        var run = await bed.RunAsync("Draft");
        return (run.GetProperty("id").GetGuid(), run.GetProperty("pending").EnumerateArray().Single().GetProperty("id").GetGuid());
    }

    private static async Task RestrictAsync(bool restricted)
    {
        await using var context = TestDatabase.CreateContext();
        await context.Database.ExecuteSqlAsync($"UPDATE owner_session SET recovery_restricted = {restricted}");
    }

    private static async Task AddActiveItemAsync()
    {
        var now = DateTime.UtcNow;
        await using var context = TestDatabase.CreateContext();
        context.Add(new MemoryItem
        {
            Id = Guid.NewGuid(), OwnerId = SingleOwnerId.OwnerId, Kind = MemoryKind.Rule, Text = "Address customers formally.",
            OriginQuote = "Address customers formally.", Origin = MemoryItemOrigin.OwnerCommand, Status = MemoryItemStatus.Active,
            CreatedUtc = now, ChangedUtc = now, ReviewUtc = now.AddDays(MemoryLimits.ReviewAfterDays),
        });
        await context.SaveChangesAsync();
    }
}
