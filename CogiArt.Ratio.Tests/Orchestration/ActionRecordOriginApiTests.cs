// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AboutMe;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Llm.Providers;
using CogiArt.Ratio.Api.Application.Actions;
using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Api.Domain.Memory;
using CogiArt.Ratio.Tests.Integration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Shouldly;

namespace CogiArt.Ratio.Tests.Orchestration;

/// <summary>
/// The record's origins that come from the prompt, a withheld answer (never compared against its raw text), a job of a direct call
/// and calls that fail or wait together. Scripted model and fake app only.
/// </summary>
[TestFixture]
[NonParallelizable]
public class ActionRecordOriginApiTests
{
    private const string OwnItem = "Always greet Madame Corvina first.";
    private const string PastedItem = "Invoices go to Basalt Partners.";
    private static readonly string ListKey = OrchestrationTestBed.Key(FakeAppPeer.ListTool);

    [Test]
    public async Task A_value_of_a_remembered_item_or_an_owner_detail_says_so()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(services: collection =>
        {
            collection.RemoveAll<IAboutMeReader>();
            collection.AddSingleton<IAboutMeReader>(new EveryDetailReader());
        });
        await SeedAsync(OwnItem, MemoryItemOrigin.OwnerCommand);
        await SeedAsync(PastedItem, MemoryItemOrigin.PastedByCommand);
        bed.Llm.Steps.Enqueue(_ => Calls("Madame Corvina", "Basalt Partners", EveryDetailReader.Marker(AboutMeKind.HomeTown)));

        await bed.RunAsync("Go");
        await bed.IdleAsync();

        (await OriginsAsync()).ShouldBe([ActionOrigins.Remembered, ActionOrigins.RememberedPasted, ActionOrigins.OwnerDetails]);
    }

    [Test]
    public async Task A_value_from_heard_text_counts_as_pasted()
    {
        await using var bed = await OrchestrationTestBed.StartAsync();
        bed.Llm.Steps.Enqueue(_ => Calls("Basalt Partners"));

        await bed.RunSegmentsAsync([OrchestrationTestBed.Speech("Look it up"), new { kind = "Heard", text = "it was Basalt Partners" }]);
        await bed.IdleAsync();

        (await OriginsAsync()).ShouldBe([ActionOrigins.PastedText]);
    }

    [Test]
    public async Task A_withheld_entry_is_never_the_origin_of_a_value_and_the_row_says_withheld()
    {
        await using var bed = await OrchestrationTestBed.StartAsync();
        bed.Peer!.OnCall = _ => FakeAppPeer.Text(DraftListSample.OneMarkedBetweenTwo());
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(OrchestrationTestBed.Key(FakeAppPeer.ListDraftsTool)));
        bed.Llm.Steps.Enqueue(_ => Calls(DraftListSample.Secret, DraftListSample.FirstOrder));

        await bed.RunAsync("Which drafts are there?");
        await bed.IdleAsync();

        (await ActionRecordRows.CallsAsync())[0].Withheld.ShouldBeTrue();
        (await OriginsAsync()).ShouldBe([ActionOrigins.None, ActionOrigins.EarlierResult]);
    }

    [Test]
    public async Task A_value_longer_than_the_cap_is_not_compared()
    {
        await using var bed = await OrchestrationTestBed.StartAsync();
        var value = new string('x', ActionRecordLimits.ComparedValueMaxChars + 1);
        bed.Llm.Steps.Enqueue(_ => Calls(value));

        await bed.RunAsync(value[..100]);
        await bed.IdleAsync();

        var argument = (await ActionRecordRows.ArgumentsAsync()).ShouldHaveSingleItem();
        argument.Compared.ShouldBeFalse();
        argument.Origin.ShouldBe(ActionOrigins.None);
    }

    [Test]
    public async Task A_direct_question_for_a_job_ends_in_its_row()
    {
        await using var bed = await OrchestrationTestBed.StartAsync();
        var jobId = Guid.NewGuid().ToString();
        var asked = 0;
        bed.Peer!.OnCall = _ => Interlocked.Increment(ref asked) == 1
            ? FakeAppPeer.Text(DictorJobStatusTests.WorkingText(jobId))
            : DictorJobEndApiTests.Refusal("noModel");
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(OrchestrationTestBed.Key(FakeAppPeer.GetWritingResultTool), new { jobId }));

        await bed.RunAsync("Is it ready?");
        await bed.IdleAsync();

        (await ActionRecordRows.CallsAsync()).ShouldHaveSingleItem().Outcome.ShouldBe(ActionCallOutcome.AnsweredWithError);
    }

    [Test]
    public async Task Two_cards_of_one_run_keep_one_row_each()
    {
        await using var bed = await OrchestrationTestBed.StartAsync();
        bed.Llm.Steps.Enqueue(_ =>
        {
            var round = ScriptedLlm.Call(OrchestrationTestBed.Key(FakeAppPeer.CreateDraftTool), new { text = "one" });
            round.FunctionCalls.AddRange(ScriptedLlm.Call(OrchestrationTestBed.Key(FakeAppPeer.CreateDraftTool), new { text = "two" }).FunctionCalls);
            return round;
        });
        var view = await bed.RunAsync("Draft both");
        var runId = view.GetProperty("id").GetGuid();
        var pending = view.GetProperty("pending").EnumerateArray().Select(card => card.GetProperty("id").GetGuid()).ToList();
        await bed.IdleAsync();

        await bed.DecideAndSettleAsync(runId, pending[0], "Approve");
        await bed.IdleAsync();
        await bed.DecideAndSettleAsync(runId, pending[1], "Decline");
        await bed.IdleAsync();

        var calls = await ActionRecordRows.CallsAsync();
        calls.Select(call => (call.OwnerAct, call.Outcome)).ShouldBe(
            [(ActionOwnerAct.Approved, ActionCallOutcome.Done), (ActionOwnerAct.Declined, ActionCallOutcome.NotRun)]);
    }

    [Test]
    public async Task A_read_that_failed_on_the_way_may_have_run_and_keeps_only_the_outcomes_name()
    {
        await using var bed = await OrchestrationTestBed.StartAsync();
        bed.Peer!.CallStatus = 500;
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(ListKey));

        await bed.RunAsync("Go");
        await bed.IdleAsync();

        var call = (await ActionRecordRows.CallsAsync()).ShouldHaveSingleItem();
        call.Outcome.ShouldBe(ActionCallOutcome.MayHaveRun);
        call.LibraryOutcome.ShouldBe("ServerError");
        call.BroughtContent.ShouldBeFalse();
    }

    [Test]
    public async Task A_call_beyond_the_budget_is_a_row_that_says_why_it_did_not_run()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(
            new Dictionary<string, string?> { ["Orchestration:MaxToolCallsPerRun"] = "1" });
        bed.Llm.Steps.Enqueue(_ => Calls("first", "second"));

        await bed.RunAsync("Go");
        await bed.IdleAsync();

        var calls = await ActionRecordRows.CallsAsync();
        calls.Select(call => (call.Outcome, call.NotRunReason)).ShouldBe(
            [(ActionCallOutcome.Done, null), (ActionCallOutcome.NotRun, ActionNotRunReason.CallBudgetReached)]);
    }

    [Test]
    public async Task A_run_that_fails_after_a_call_keeps_its_rows_and_says_it_stopped()
    {
        await using var bed = await OrchestrationTestBed.StartAsync();
        bed.Llm.Steps.Enqueue(_ => Calls("first"));
        bed.Llm.Steps.Enqueue(_ => throw new InvalidOperationException("model down"));

        await bed.RunAsync("Go");
        await bed.IdleAsync();

        (await ActionRecordRows.CallsAsync()).ShouldHaveSingleItem().Outcome.ShouldBe(ActionCallOutcome.Done);
        var run = (await ActionRecordRows.RunsAsync()).ShouldHaveSingleItem();
        run.Status.ShouldBe(OrchestrationRunStatus.Stopped);
        run.StopReason.ShouldBe(OrchestrationStopReason.ModelFailed);
    }

    [Test]
    public async Task A_read_cancelled_while_it_is_on_its_way_may_have_run()
    {
        await using var bed = await OrchestrationTestBed.StartAsync();
        bed.Peer!.StallCalls = true;
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(ListKey));
        var started = await bed.StartRunAsync("Go");
        var deadline = DateTime.UtcNow.AddSeconds(30);
        while (!bed.Peer.Methods.Contains(FakeAppPeer.ToolsCallMethod))
        {
            DateTime.UtcNow.ShouldBeLessThan(deadline);
            await Task.Delay(25);
        }

        await bed.CancelAsync(started.GetProperty("id").GetGuid());
        await bed.IdleAsync();

        var call = (await ActionRecordRows.CallsAsync()).ShouldHaveSingleItem();
        call.Outcome.ShouldBe(ActionCallOutcome.MayHaveRun);
        call.LibraryOutcome.ShouldBeNull();
        (await ActionRecordRows.RunsAsync()).Single().StopReason.ShouldBe(OrchestrationStopReason.Cancelled);
    }

    [Test]
    public async Task An_approved_write_without_an_answer_may_have_run()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(callDeadlineSeconds: 1);
        bed.Peer!.StallCalls = true;
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(OrchestrationTestBed.Key(FakeAppPeer.CreateDraftTool), new { text = "one" }));
        var view = await bed.RunAsync("Draft");
        await bed.IdleAsync();

        await bed.DecideAndSettleAsync(
            view.GetProperty("id").GetGuid(), view.GetProperty("pending").EnumerateArray().Single().GetProperty("id").GetGuid(), "Approve");
        await bed.IdleAsync();

        var call = (await ActionRecordRows.CallsAsync()).ShouldHaveSingleItem();
        call.OwnerAct.ShouldBe(ActionOwnerAct.Approved);
        call.Outcome.ShouldBe(ActionCallOutcome.MayHaveRun);
        call.LibraryOutcome.ShouldBe("OutcomeUnknown");
    }

    [Test]
    public async Task A_row_stored_although_its_write_reported_a_failure_is_written_again_without_harm()
    {
        var builder = new KeepingBuilder();
        await using var bed = await OrchestrationTestBed.StartAsync(services: collection =>
        {
            collection.RemoveAll<IActionCallBuilder>();
            collection.AddSingleton<IActionCallBuilder>(builder);
        });
        bed.Llm.Steps.Enqueue(_ => Calls("first"));
        var view = await bed.RunAsync("Go");
        await bed.IdleAsync();
        using var scope = bed.Factory.Services.CreateScope();
        var state = bed.Factory.Services.GetRequiredService<OrchestrationRunStore>().Find(
            view.GetProperty("id").GetGuid(), scope.ServiceProvider.GetRequiredService<ICurrentOwnerId>().Value)!;
        var entry = builder.Built.ShouldHaveSingleItem();
        entry.SavedRevision = 0;
        entry.Call.HistoryCut = true;

        await bed.Factory.Services.GetRequiredService<IActionRecordArchive>().SaveAsync(state);

        (await ActionRecordRows.CallsAsync()).ShouldHaveSingleItem().HistoryCut.ShouldBeTrue();
        (await ActionRecordRows.ArgumentsAsync()).ShouldHaveSingleItem();
    }

    private sealed class KeepingBuilder : IActionCallBuilder
    {
        private readonly ActionCallBuilder _builder = new();

        public List<ActionEntry> Built { get; } = [];

        public ActionEntry Build(ActionAttempt attempt)
        {
            var entry = _builder.Build(attempt);
            Built.Add(entry);
            return entry;
        }

        public ActionRun BuildRun(Guid runId, int ownerId, Guid conversationId, DateTime startedUtc) =>
            _builder.BuildRun(runId, ownerId, conversationId, startedUtc);
    }

    private static LLMProviderResponse Calls(params string[] filters)
    {
        var round = ScriptedLlm.Call(ListKey, new { filter = filters[0] });
        round.FunctionCalls.AddRange(filters.Skip(1).SelectMany(value => ScriptedLlm.Call(ListKey, new { filter = value }).FunctionCalls));
        return round;
    }

    private static async Task<List<ActionOrigins>> OriginsAsync()
    {
        var arguments = (await ActionRecordRows.ArgumentsAsync()).ToDictionary(row => row.CallId);
        return (await ActionRecordRows.CallsAsync()).Where(call => arguments.ContainsKey(call.Id))
            .Select(call => arguments[call.Id].Origin).ToList();
    }

    private static async Task SeedAsync(string text, MemoryItemOrigin origin)
    {
        var now = DateTime.UtcNow;
        await using var context = TestDatabase.CreateContext();
        context.Add(new MemoryItem
        {
            Id = Guid.NewGuid(), OwnerId = SingleOwnerId.OwnerId, Kind = MemoryKind.Rule, Text = text, OriginQuote = "Original",
            Origin = origin, Status = MemoryItemStatus.Active, CreatedUtc = now, ChangedUtc = now,
            ReviewUtc = now.AddDays(MemoryLimits.ReviewAfterDays),
        });
        await context.SaveChangesAsync();
    }
}
