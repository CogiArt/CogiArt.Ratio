// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Text.Json;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Llm.Providers;
using CogiArt.Ratio.Api.Application.Actions;
using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Ratio.Tests.Orchestration;

/// <summary>
/// The content-free record of actions on a real host: which rows a run leaves, where an argument's value is said to come from, how a
/// row follows the owner's click, a Dictor job, a stop and a restart, and what deletes rows. Scripted model and fake app only.
/// </summary>
[TestFixture]
[NonParallelizable]
public class ActionRecordApiTests
{
    private const string RecordPath = "/api/memory/record";
    private const string ConversationsPath = "/api/conversations";
    private const string Approve = "Approve";
    private const string Decline = "Decline";
    private const string Filter = "filter";
    private static readonly string ListKey = OrchestrationTestBed.Key(FakeAppPeer.ListTool);
    private static readonly string CreateKey = OrchestrationTestBed.Key(FakeAppPeer.CreateDraftTool);

    [Test]
    public async Task A_run_without_a_tool_call_leaves_no_row()
    {
        await using var bed = await OrchestrationTestBed.StartAsync();

        await bed.RunAsync("Hello there");
        await bed.IdleAsync();

        (await ActionRecordRows.RunsAsync()).ShouldBeEmpty();
        (await ActionRecordRows.CallsAsync()).ShouldBeEmpty();
    }

    [Test]
    public async Task A_read_is_one_row_with_the_catalogued_tool_and_the_argument_name()
    {
        await using var bed = await OrchestrationTestBed.StartAsync();
        Script(bed, ScriptedLlm.Call(ListKey, new { filter = "invoices" }));

        var view = await bed.RunAsync("Show me the invoices please");
        await bed.IdleAsync();

        var run = (await ActionRecordRows.RunsAsync()).ShouldHaveSingleItem();
        run.RunId.ShouldBe(view.GetProperty("id").GetGuid());
        run.Status.ShouldBe(OrchestrationRunStatus.Answered);
        run.StartedBy.ShouldBe(ActionStartedBy.Owner);
        var call = (await ActionRecordRows.CallsAsync()).ShouldHaveSingleItem();
        call.Tool.ShouldBe(FakeAppPeer.ListTool);
        call.KnownApp.ShouldBe(ActionKnownApp.Dictor);
        call.ConnectionId.ShouldNotBeNull();
        call.Reads.ShouldBeTrue();
        call.Outcome.ShouldBe(ActionCallOutcome.Done);
        call.LibraryOutcome.ShouldBe("Ok");
        call.BroughtContent.ShouldBeTrue();
        call.ResultsBefore.ShouldBeFalse();
        var argument = (await ActionRecordRows.ArgumentsAsync()).ShouldHaveSingleItem();
        argument.Name.ShouldBe(Filter);
        argument.Compared.ShouldBeTrue();
        argument.Origin.ShouldBe(ActionOrigins.OwnerSpeech);
    }

    [Test]
    public async Task Each_value_says_where_it_was_found_and_a_short_one_is_not_compared()
    {
        await using var bed = await OrchestrationTestBed.StartAsync();
        bed.Peer!.OnCall = _ => FakeAppPeer.Text("Order   ZEBRA-CROSSING is open");
        bed.Llm.Steps.Enqueue(_ => Calls("nothing", "from the mail", "zebra-crossing"));
        bed.Llm.Steps.Enqueue(_ => Calls("ZEBRA-CROSSING", "abc", "made up value", "NAME-0001"));

        await bed.RunSegmentsAsync([OrchestrationTestBed.Speech("Look at this"), OrchestrationTestBed.Pasted("A text from the mail")]);
        await bed.IdleAsync();

        var calls = await ActionRecordRows.CallsAsync();
        var arguments = (await ActionRecordRows.ArgumentsAsync()).ToDictionary(row => row.CallId);
        var found = calls.Select(call => (arguments[call.Id].Origin, arguments[call.Id].Compared)).ToList();
        found[0].ShouldBe((ActionOrigins.None, true));
        found[1].ShouldBe((ActionOrigins.PastedText, true));
        found[2].ShouldBe((ActionOrigins.None, true), "the comparison is exact");
        found[3].ShouldBe((ActionOrigins.EarlierResult, true));
        found[4].ShouldBe((ActionOrigins.None, false));
        found[5].ShouldBe((ActionOrigins.None, true));
        found[6].ShouldBe((ActionOrigins.Placeholder, true));
        calls[0].PastedBefore.ShouldBeTrue();
        calls[2].ResultsBefore.ShouldBeFalse("results of the same round are not read yet");
        calls[3].ResultsBefore.ShouldBeTrue();
    }

    [Test]
    public async Task An_unknown_function_and_a_key_outside_the_schema_are_counted_and_not_named()
    {
        await using var bed = await OrchestrationTestBed.StartAsync();
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call("dictor__invented_tool", new { alpha = "one", beta = "two" }));
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(ListKey, new { filter = "value", invented_key = "value" }));

        await bed.RunAsync("Go");
        await bed.IdleAsync();

        var calls = await ActionRecordRows.CallsAsync();
        calls[0].Tool.ShouldBeNull();
        calls[0].ConnectionId.ShouldBeNull();
        calls[0].Outcome.ShouldBe(ActionCallOutcome.NotRun);
        calls[0].NotRunReason.ShouldBe(ActionNotRunReason.UnknownFunction);
        calls[0].UnknownArguments.ShouldBe(2);
        calls[1].UnknownArguments.ShouldBe(1);
        (await ActionRecordRows.ArgumentsAsync()).ShouldHaveSingleItem().Name.ShouldBe(Filter);
    }

    [TestCase(Approve, ActionOwnerAct.Approved, ActionCallOutcome.Done)]
    [TestCase(Decline, ActionOwnerAct.Declined, ActionCallOutcome.NotRun)]
    public async Task The_owners_click_updates_the_waiting_row(string decision, ActionOwnerAct act, ActionCallOutcome outcome)
    {
        await using var bed = await OrchestrationTestBed.StartAsync();
        var (runId, pendingId) = await WaitingAsync(bed);
        var waiting = (await ActionRecordRows.CallsAsync()).ShouldHaveSingleItem();
        waiting.Outcome.ShouldBe(ActionCallOutcome.Waiting);
        waiting.ConfirmReason.ShouldBe(ActionConfirmReason.ToolPolicy);
        (await ActionRecordRows.RunsAsync()).Single().Status.ShouldBe(OrchestrationRunStatus.AwaitingConfirmation);

        await bed.DecideAndSettleAsync(runId, pendingId, decision);
        await bed.IdleAsync();

        var call = (await ActionRecordRows.CallsAsync()).ShouldHaveSingleItem();
        call.Id.ShouldBe(waiting.Id);
        call.OwnerAct.ShouldBe(act);
        call.Outcome.ShouldBe(outcome);
        call.BroughtContent.ShouldBe(decision == Approve, "what the model got of a confirmed call is noted");
        (await ActionRecordRows.RunsAsync()).ShouldHaveSingleItem().Status.ShouldBe(OrchestrationRunStatus.Answered);
    }

    [Test]
    public async Task Two_identical_waiting_calls_are_one_waiting_row_and_one_that_did_not_run()
    {
        await using var bed = await OrchestrationTestBed.StartAsync();
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(CreateKey, new { text = "twice" }, repeat: 2));
        var view = await bed.RunAsync("Draft it");
        await bed.IdleAsync();
        var pending = view.GetProperty("pending").EnumerateArray().ToList();

        await bed.DecideAndSettleAsync(view.GetProperty("id").GetGuid(), pending[0].GetProperty("id").GetGuid(), Approve);
        await bed.IdleAsync();

        var calls = await ActionRecordRows.CallsAsync();
        calls.Count.ShouldBe(2);
        calls[0].Outcome.ShouldBe(ActionCallOutcome.Done);
        calls[1].Outcome.ShouldBe(ActionCallOutcome.NotRun);
        calls[1].NotRunReason.ShouldBe(ActionNotRunReason.SameAsWaitingCall);
        bed.Peer!.CallsOf(FakeAppPeer.CreateDraftTool).ShouldBe(1);
    }

    [Test]
    public async Task A_cancel_leaves_the_waiting_row_as_not_run()
    {
        await using var bed = await OrchestrationTestBed.StartAsync();
        var (runId, _) = await WaitingAsync(bed);

        (await bed.CancelAsync(runId)).StatusCode.ShouldBe(HttpStatusCode.OK);

        var call = (await ActionRecordRows.CallsAsync()).ShouldHaveSingleItem();
        call.Outcome.ShouldBe(ActionCallOutcome.NotRun);
        call.OwnerAct.ShouldBe(ActionOwnerAct.None);
        (await ActionRecordRows.RunsAsync()).Single().StopReason.ShouldBe(OrchestrationStopReason.Cancelled);
    }

    [Test]
    public async Task An_expired_card_is_stored_as_expired_at_the_next_access()
    {
        await using var bed = await OrchestrationTestBed.StartAsync();
        var (runId, _) = await WaitingAsync(bed);
        State(bed, runId).ExpireOverdue(DateTime.UtcNow.AddDays(1));

        await bed.ReadAsync(runId);

        var call = (await ActionRecordRows.CallsAsync()).ShouldHaveSingleItem();
        call.Outcome.ShouldBe(ActionCallOutcome.NotRun);
        call.OwnerAct.ShouldBe(ActionOwnerAct.Expired);
        (await ActionRecordRows.RunsAsync()).Single().StopReason.ShouldBe(OrchestrationStopReason.RunExpired);
    }

    [Test]
    public async Task A_restart_settles_the_waiting_row()
    {
        await using var bed = await OrchestrationTestBed.StartAsync();
        await WaitingAsync(bed);

        await bed.RestartAsync();

        var call = (await ActionRecordRows.CallsAsync()).ShouldHaveSingleItem();
        call.Outcome.ShouldBe(ActionCallOutcome.NotRun);
        var run = (await ActionRecordRows.RunsAsync()).ShouldHaveSingleItem();
        run.Status.ShouldBe(OrchestrationRunStatus.Stopped);
        run.StopReason.ShouldBe(OrchestrationStopReason.Interrupted);
    }

    [TestCase("done", ActionCallOutcome.Done)]
    [TestCase("refused", ActionCallOutcome.AnsweredWithError)]
    [TestCase("unreadable", ActionCallOutcome.MayHaveRun)]
    public async Task A_confirmed_Dictor_job_ends_in_the_same_row(string end, ActionCallOutcome expected)
    {
        await using var bed = await OrchestrationTestBed.StartAsync();
        var jobId = Guid.NewGuid().ToString();
        bed.Peer!.OnCall = request => request.Name == FakeAppPeer.CreateDraftTool
            ? FakeAppPeer.Text(DictorJobStatusTests.WorkingText(jobId))
            : end switch
            {
                "done" => DictorJobEndApiTests.Framed("done", "Open", "Written."),
                "refused" => DictorJobEndApiTests.Refusal("noModel"),
                _ => FakeAppPeer.Text("All fine"),
            };
        var (runId, pendingId) = await WaitingAsync(bed);

        await bed.DecideAndSettleAsync(runId, pendingId, Approve);
        await bed.IdleAsync();

        var call = (await ActionRecordRows.CallsAsync()).ShouldHaveSingleItem();
        call.Outcome.ShouldBe(expected);
        call.OwnerAct.ShouldBe(ActionOwnerAct.Approved);
    }

    [Test]
    public async Task Deleting_a_conversation_by_hand_removes_its_rows()
    {
        await using var bed = await OrchestrationTestBed.StartAsync();
        Script(bed, ScriptedLlm.Call(ListKey));
        var first = await bed.RunAsync("First");
        await bed.IdleAsync();
        Script(bed, ScriptedLlm.Call(ListKey));
        var second = await bed.RunAsync("Second");
        await bed.IdleAsync();

        var deleted = await bed.Client.DeleteAsync($"{ConversationsPath}/{first.GetProperty("id").GetGuid()}");

        deleted.IsSuccessStatusCode.ShouldBeTrue();
        (await ActionRecordRows.RunsAsync()).ShouldHaveSingleItem().RunId.ShouldBe(second.GetProperty("id").GetGuid());
        (await ActionRecordRows.CallsAsync()).ShouldHaveSingleItem();
    }

    [Test]
    public async Task An_expiring_conversation_keeps_its_rows_and_400_days_remove_them()
    {
        await using var bed = await OrchestrationTestBed.StartAsync();
        Script(bed, ScriptedLlm.Call(ListKey, new { filter = "value" }));
        await bed.RunAsync("Go");
        await bed.IdleAsync();
        var archive = bed.Factory.Services.GetRequiredService<IConversationArchive>();
        await AgeAsync("UPDATE conversation_runs SET last_message_utc = now() - interval '9000 hours'");

        await archive.DeleteExpiredAsync(CancellationToken.None);

        (await ActionRecordRows.CallsAsync()).ShouldHaveSingleItem();
        var record = bed.Factory.Services.GetRequiredService<IActionRecordArchive>();
        await AgeAsync($"UPDATE action_runs SET started_utc = now() - interval '{ActionRecordLimits.RetentionDays - 1} days'");
        await record.DeleteExpiredAsync(CancellationToken.None);
        (await ActionRecordRows.RunsAsync()).ShouldHaveSingleItem();

        await AgeAsync($"UPDATE action_runs SET started_utc = now() - interval '{ActionRecordLimits.RetentionDays + 1} days'");
        await record.DeleteExpiredAsync(CancellationToken.None);

        (await ActionRecordRows.DumpAsync()).ShouldBeEmpty();
    }

    [Test]
    public async Task The_owner_sees_the_count_and_the_period_and_a_deleted_record_stays_deleted()
    {
        await using var bed = await OrchestrationTestBed.StartAsync();
        var (runId, pendingId) = await WaitingAsync(bed);
        var summary = JsonDocument.Parse(await bed.Client.GetStringAsync(RecordPath)).RootElement;
        summary.GetProperty("count").GetInt32().ShouldBe(1);
        summary.GetProperty("keptDays").GetInt32().ShouldBe(400);

        var deleted = await bed.Client.DeleteAsync(RecordPath);
        deleted.StatusCode.ShouldBe(HttpStatusCode.OK);
        JsonDocument.Parse(await deleted.Content.ReadAsStringAsync()).RootElement.GetProperty("count").GetInt32().ShouldBe(0);
        await bed.DecideAndSettleAsync(runId, pendingId, Approve);
        await bed.IdleAsync();

        (await ActionRecordRows.DumpAsync()).ShouldBeEmpty();
    }

    [Test]
    public async Task The_record_is_not_deleted_while_a_run_works()
    {
        await using var bed = await OrchestrationTestBed.StartAsync();
        Script(bed, ScriptedLlm.Call(ListKey));
        await bed.RunAsync("Go");
        await bed.IdleAsync();
        using var lease = await bed.HoldOwnerGateAsync();

        (await bed.Client.DeleteAsync(RecordPath)).StatusCode.ShouldBe(HttpStatusCode.Conflict);

        (await ActionRecordRows.CallsAsync()).ShouldHaveSingleItem();
    }

    private static LLMProviderResponse Calls(params string[] filters)
    {
        var round = ScriptedLlm.Call(ListKey, new { filter = filters[0] });
        round.FunctionCalls.AddRange(filters.Skip(1).SelectMany(value => ScriptedLlm.Call(ListKey, new { filter = value }).FunctionCalls));
        return round;
    }

    private static void Script(OrchestrationTestBed bed, LLMProviderResponse call) =>
        bed.Llm.Steps.Enqueue(_ => call);

    private static async Task<(Guid RunId, Guid PendingId)> WaitingAsync(OrchestrationTestBed bed)
    {
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(CreateKey, new { text = "Write to them" }));
        var view = await bed.RunAsync("Draft");
        await bed.IdleAsync();
        return (view.GetProperty("id").GetGuid(), view.GetProperty("pending").EnumerateArray().Single().GetProperty("id").GetGuid());
    }

    private static OrchestrationRunState State(OrchestrationTestBed bed, Guid runId)
    {
        using var scope = bed.Factory.Services.CreateScope();
        var ownerId = scope.ServiceProvider.GetRequiredService<ICurrentOwnerId>().Value;
        return bed.Factory.Services.GetRequiredService<OrchestrationRunStore>().Find(runId, ownerId).ShouldNotBeNull();
    }

    private static async Task AgeAsync(string statement)
    {
        await using var context = TestDatabase.CreateContext();
        await context.Database.ExecuteSqlRawAsync(statement);
    }
}
