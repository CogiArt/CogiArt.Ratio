// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using CogiArt.Common.Api.Core;
using CogiArt.Ratio.Api.Application.Orchestration;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Ratio.Tests.Orchestration;

/// <summary>
/// The runs routes with a run that belongs to another owner than the signed-in one: start with its id as <c>continueRunId</c>, read,
/// cancel and decide all answer 404 (not 403, not 200) and leave the foreign run as it was. The foreign run is put into the real run
/// store under another owner id, waiting for a confirmation; the calls go through the real routes and the real owner session.
/// </summary>
[TestFixture]
[NonParallelizable]
public class OtherOwnerRunsTests
{
    private const string ForeignMessage = "The other owner's request";
    private const string ForeignApp = "Dictor";
    private const string ForeignTool = "create_draft";
    private const string ForeignArguments = "{}";
    private static readonly TimeSpan PendingLifetime = TimeSpan.FromHours(1);

    [Test]
    public async Task Starting_with_the_run_of_another_owner_as_the_one_to_continue_answers_404_and_changes_nothing()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        var foreign = AddForeignRun(bed);
        var messagesBefore = foreign.Run.View().Messages.Count;

        var response = await bed.Client.PostAsJsonAsync(OrchestrationTestBed.RunsPath, new { message = "Hello", continueRunId = foreign.Run.Id });

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        bed.Llm.Requests.ShouldBeEmpty();
        foreign.Run.View().Messages.Count.ShouldBe(messagesBefore);
        foreign.Run.Status.ShouldBe(OrchestrationRunStatus.AwaitingConfirmation);
    }

    [Test]
    public async Task Reading_the_run_of_another_owner_answers_404_while_the_own_run_reads()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        var own = await bed.RunAsync("Hello");
        var foreign = AddForeignRun(bed);

        (await bed.Client.GetAsync($"{OrchestrationTestBed.RunsPath}/{own.GetProperty("id").GetGuid()}")).StatusCode.ShouldBe(HttpStatusCode.OK);
        var response = await bed.Client.GetAsync($"{OrchestrationTestBed.RunsPath}/{foreign.Run.Id}");

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await response.Content.ReadAsStringAsync()).ShouldNotContain(ForeignMessage);
    }

    [Test]
    public async Task Cancelling_the_run_of_another_owner_answers_404_and_leaves_it_waiting()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        var foreign = AddForeignRun(bed);

        var response = await bed.CancelAsync(foreign.Run.Id);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        foreign.Run.Status.ShouldBe(OrchestrationRunStatus.AwaitingConfirmation);
        foreign.Run.StopReason.ShouldBe(OrchestrationStopReason.None);
        foreign.Run.Cancellation.IsCancellationRequested.ShouldBeFalse();
    }

    [Test]
    public async Task Deciding_on_a_call_of_the_run_of_another_owner_answers_404_and_applies_nothing()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        var foreign = AddForeignRun(bed);

        var response = await bed.DecideAsync(foreign.Run.Id, foreign.PendingId, "Approve");

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        foreign.Run.Status.ShouldBe(OrchestrationRunStatus.AwaitingConfirmation);
        foreign.Run.IsWaitingFor(foreign.PendingId).ShouldBeTrue();
        foreign.Run.View().Pending.Count.ShouldBe(1);
        bed.Llm.Requests.ShouldBeEmpty();
    }

    private static ForeignRun AddForeignRun(OrchestrationTestBed bed)
    {
        using var scope = bed.Factory.Services.CreateScope();
        var signedInOwnerId = scope.ServiceProvider.GetRequiredService<ICurrentOwnerId>().Value;
        var clock = bed.Factory.Services.GetRequiredService<TimeProvider>();
        var now = clock.GetUtcNow().UtcDateTime;
        var runId = Guid.NewGuid();
        var pendingId = Guid.NewGuid();
        var run = new OrchestrationRunState(runId, signedInOwnerId + 1, runId, [], now);
        run.AddOwnerMessage([new MessageSegment(MessageSegmentKind.Speech, ForeignMessage)]);
        run.AddPending(new PendingConfirmationView(pendingId, ForeignApp, ForeignTool, null, ForeignArguments, now + PendingLifetime));
        run.Await();
        bed.Factory.Services.GetRequiredService<OrchestrationRunStore>().Add(run);
        return new ForeignRun(run, pendingId);
    }

    private sealed record ForeignRun(OrchestrationRunState Run, Guid PendingId);
}
