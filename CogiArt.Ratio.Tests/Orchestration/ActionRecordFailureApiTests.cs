// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Text.Json;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Llm.Providers;
using CogiArt.Ratio.Api.Application.Actions;
using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Api.Infrastructure.Persistence;
using CogiArt.Ratio.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Shouldly;

namespace CogiArt.Ratio.Tests.Orchestration;

/// <summary>
/// What can go wrong around the record: data of another app or of the model that cannot be read, a failing comparison, a database
/// that refuses or hangs, and a deletion while a row is being stored. Rows are still built where the plain row can be, the run is
/// never changed, and deleted rows stay deleted. Scripted model and fake app only.
/// </summary>
[TestFixture]
[NonParallelizable]
public class ActionRecordFailureApiTests
{
    private const string DoubledKey = "{\"a\":\"first\",\"a\":\"second\"}";
    private const string LoneSurrogate = "[\"\\ud800\"]";
    private const string SurrogateBesideText = "[\"\\ud800\",\"ZEBRA-CROSSING\"]";
    private const string DeeplyNested = "[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[\"x\"]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]";
    private const int RunsHeld = 4;
    private static readonly string ListKey = OrchestrationTestBed.Key(FakeAppPeer.ListTool);
    private static readonly string CreateKey = OrchestrationTestBed.Key(FakeAppPeer.CreateDraftTool);

    [TestCase(DoubledKey)]
    [TestCase(LoneSurrogate)]
    [TestCase(DeeplyNested)]
    public async Task An_answer_that_cannot_be_read_does_not_switch_the_record_off(string payload)
    {
        await using var bed = await OrchestrationTestBed.StartAsync();
        bed.Peer!.OnCall = request => FakeAppPeer.Text(request.Name == FakeAppPeer.ListTool ? payload : "ok");
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(ListKey));
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(ListKey, new { filter = "after that answer" }));
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(CreateKey, new { text = "after that answer" }));

        await RunAndApproveAsync(bed, "Look after that answer");

        var calls = await ActionRecordRows.CallsAsync();
        calls.Select(call => call.Outcome).ShouldBe([ActionCallOutcome.Done, ActionCallOutcome.Done, ActionCallOutcome.Done]);
        calls[2].OwnerAct.ShouldBe(ActionOwnerAct.Approved);
        var arguments = await ActionRecordRows.ArgumentsAsync();
        arguments.Count.ShouldBe(2);
        arguments.ShouldAllBe(argument => argument.Compared && argument.Origin == ActionOrigins.OwnerSpeech);
    }

    [Test]
    public async Task An_unreadable_value_costs_only_itself()
    {
        await using var bed = await OrchestrationTestBed.StartAsync();
        bed.Peer!.OnCall = _ => FakeAppPeer.Text(SurrogateBesideText);
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(ListKey));
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(ListKey, new { filter = "ZEBRA-CROSSING" }));

        await RunAsync(bed);

        (await ActionRecordRows.ArgumentsAsync()).ShouldHaveSingleItem().Origin.ShouldBe(ActionOrigins.EarlierResult);
    }

    [TestCase("\"a\\u0000bcdef\"")]
    [TestCase("{\"a\":1,\"a\":2}")]
    [TestCase("[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[1]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]]")]
    public async Task Odd_argument_values_of_the_model_still_give_a_row(string raw)
    {
        await using var bed = await OrchestrationTestBed.StartAsync();
        var value = JsonDocument.Parse(raw).RootElement.Clone();
        bed.Llm.Steps.Enqueue(_ =>
        {
            var round = ScriptedLlm.Call(ListKey);
            round.FunctionCalls[0].Parameters = new Dictionary<string, object> { ["filter"] = value };
            return round;
        });

        var view = await bed.RunAsync("Go");
        await bed.IdleAsync();
        (await ActionRecordRows.CallsAsync()).ShouldHaveSingleItem();
        (await ActionRecordRows.ArgumentsAsync()).ShouldHaveSingleItem().Name.ShouldBe("filter");
    }

    [Test]
    public async Task A_value_that_cannot_be_read_is_named_and_not_compared_and_the_others_are()
    {
        await using var bed = await OrchestrationTestBed.StartAsync();
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(ListKey));
        var state = State(bed, (await RunAsync(bed)).GetProperty("id").GetGuid());

        foreach (var (raw, compared) in new[] { ("\"\\ud800\"", false), ("\"readable\"", true) })
        {
            var entry = new ActionCallBuilder().Build(new ActionAttempt(
                state.OwnerId, state.Id, state.Actions.NextOrdinal(), DateTime.UtcNow, state.Toolset,
                new LLMFunctionCall
                {
                    FunctionName = ListKey,
                    Parameters = new Dictionary<string, object> { ["filter"] = JsonDocument.Parse(raw).RootElement.Clone() },
                },
                null, false, null, () => new ActionSearchTexts([], [], [], ActionPromptTexts.None), _ => { }));

            var argument = entry.Arguments.ShouldHaveSingleItem();
            argument.Name.ShouldBe("filter");
            argument.Compared.ShouldBe(compared);
        }
    }

    [Test]
    public async Task A_failing_lookup_still_leaves_the_row_with_its_arguments_named()
    {
        using var logs = new CapturingLoggerProvider();
        await using var bed = await OrchestrationTestBed.StartAsync(services: collection =>
        {
            collection.AddSingleton<ILoggerProvider>(logs);
            collection.RemoveAll<IActionCallBuilder>();
            collection.AddSingleton<IActionCallBuilder>(new LookupFailingBuilder());
        });
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(ListKey, new { filter = "something" }));

        await RunAsync(bed);

        (await ActionRecordRows.CallsAsync()).ShouldHaveSingleItem().Outcome.ShouldBe(ActionCallOutcome.Done);
        var argument = (await ActionRecordRows.ArgumentsAsync()).ShouldHaveSingleItem();
        argument.Name.ShouldBe("filter");
        argument.Compared.ShouldBeFalse();
        logs.AllText.ShouldContain("an argument could not be compared (InvalidOperationException)");
        logs.AllText.ShouldNotContain(LookupFailingBuilder.Message);
    }

    [Test]
    public async Task A_database_that_refuses_the_rows_leaves_the_run_unchanged()
    {
        using var logs = new CapturingLoggerProvider();
        await using var bed = await OrchestrationTestBed.StartAsync(
            services: collection => collection.AddSingleton<ILoggerProvider>(logs));
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(ListKey));
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text("All read."));
        await ExecuteAsync("ALTER TABLE action_calls RENAME TO action_calls_hidden");
        try
        {
            var view = await bed.RunAsync("Go");
            await bed.IdleAsync();

            ShouldBeAnswered(bed, view);
        }
        finally
        {
            await ExecuteAsync("ALTER TABLE action_calls_hidden RENAME TO action_calls");
        }

        (await ActionRecordRows.DumpAsync()).ShouldBeEmpty();
        logs.AllText.ShouldContain("its record could not be stored");
    }

    [Test]
    public async Task A_database_that_hangs_holds_a_run_no_longer_than_the_limit_of_each_write()
    {
        await using var bed = await OrchestrationTestBed.StartAsync();
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(ListKey));
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text("All read."));
        await using var context = TestDatabase.CreateContext();
        await using var held = await LockAsync(context);
        var watch = Stopwatch.StartNew();

        var view = await bed.RunAsync("Go");
        await bed.IdleAsync();

        ShouldBeAnswered(bed, view);
        watch.Elapsed.ShouldBeGreaterThan(TimeSpan.FromMilliseconds(ActionRecordLimits.StoreTimeoutMilliseconds));
        watch.Elapsed.ShouldBeLessThan(TimeSpan.FromSeconds(20));
        await held.RollbackAsync();
    }

    [Test]
    public async Task One_time_limit_holds_for_all_runs_stored_without_their_work()
    {
        await using var bed = await OrchestrationTestBed.StartAsync();
        var states = new List<OrchestrationRunState>();
        for (var index = 0; index < RunsHeld; index++)
        {
            bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(ListKey));
            states.Add(State(bed, (await RunAsync(bed)).GetProperty("id").GetGuid()));
        }

        var record = bed.Factory.Services.GetRequiredService<IActionRecordArchive>();
        await ExecuteAsync("TRUNCATE action_runs CASCADE");
        foreach (var state in states)
        {
            state.Actions.Forget();
            state.Actions.Add(Entry(state));
        }

        await using (var context = TestDatabase.CreateContext())
        {
            await using var held = await LockAsync(context);
            var watch = Stopwatch.StartNew();

            await record.SaveChangedAsync();

            watch.Elapsed.ShouldBeLessThan(TimeSpan.FromMilliseconds(2 * ActionRecordLimits.StoreTimeoutMilliseconds));
            await held.RollbackAsync();
        }

        (await ActionRecordRows.CallsAsync()).ShouldBeEmpty();
        await record.SaveChangedAsync();
        (await ActionRecordRows.CallsAsync()).Count.ShouldBe(RunsHeld);
    }

    [TestCase(true, true)]
    [TestCase(true, false)]
    [TestCase(false, true)]
    [TestCase(false, false)]
    public async Task A_deletion_racing_a_save_leaves_no_row(bool wholeRecord, bool saveFirst)
    {
        await using var bed = await OrchestrationTestBed.StartAsync();
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(ListKey));
        var state = State(bed, (await RunAsync(bed)).GetProperty("id").GetGuid());
        var record = bed.Factory.Services.GetRequiredService<IActionRecordArchive>();
        var conversations = bed.Factory.Services.GetRequiredService<IConversationArchive>();
        state.Actions.Add(Entry(state));
        Task Save() => record.SaveAsync(state);
        Task Delete() => wholeRecord ? record.DeleteAllAsync(state.OwnerId) : conversations.DeleteAsync(state.OwnerId, state.ConversationId);
        Task first;
        Task second;
        await using (var context = TestDatabase.CreateContext())
        {
            await using var held = await LockAsync(context);
            first = Task.Run(saveFirst ? Save : Delete);
            await Task.Delay(TimeSpan.FromMilliseconds(300));
            second = Task.Run(saveFirst ? Delete : Save);
            await Task.Delay(TimeSpan.FromMilliseconds(300));
            await held.RollbackAsync();
        }

        await Task.WhenAll(first, second);

        (await ActionRecordRows.DumpAsync()).ShouldBeEmpty();
    }

    /// <summary>A further call of the run that is not stored yet.</summary>
    private static ActionEntry Entry(OrchestrationRunState state) => new ActionCallBuilder().Build(new ActionAttempt(
        state.OwnerId, state.Id, state.Actions.NextOrdinal(), DateTime.UtcNow, state.Toolset,
        new LLMFunctionCall { FunctionName = ListKey, Parameters = [] }, null, false, null,
        () => throw new InvalidOperationException(), _ => { }));

    private static async Task<IDbContextTransaction> LockAsync(RatioDbContext context)
    {
        var transaction = await context.Database.BeginTransactionAsync();
        await context.Database.ExecuteSqlRawAsync("LOCK TABLE action_runs, action_calls IN ACCESS EXCLUSIVE MODE");
        return transaction;
    }

    private static async Task ExecuteAsync(string statement)
    {
        await using var context = TestDatabase.CreateContext();
        await context.Database.ExecuteSqlRawAsync(statement);
    }

    private static void ShouldBeAnswered(OrchestrationTestBed bed, JsonElement view)
    {
        view.GetProperty("status").GetString().ShouldBe(nameof(OrchestrationRunStatus.Answered));
        view.GetRawText().ShouldContain("All read.");
        bed.Peer!.CallsOf(FakeAppPeer.ListTool).ShouldBe(1);
    }

    private static async Task<JsonElement> RunAsync(OrchestrationTestBed bed)
    {
        var view = await bed.RunAsync("Go");
        await bed.IdleAsync();
        return view;
    }

    private static async Task RunAndApproveAsync(OrchestrationTestBed bed, string message)
    {
        var view = await bed.RunAsync(message);
        await bed.IdleAsync();
        await bed.DecideAndSettleAsync(
            view.GetProperty("id").GetGuid(), view.GetProperty("pending").EnumerateArray().Single().GetProperty("id").GetGuid(), "Approve");
        await bed.IdleAsync();
    }

    private static OrchestrationRunState State(OrchestrationTestBed bed, Guid runId)
    {
        using var scope = bed.Factory.Services.CreateScope();
        var ownerId = scope.ServiceProvider.GetRequiredService<ICurrentOwnerId>().Value;
        return bed.Factory.Services.GetRequiredService<OrchestrationRunStore>().Find(runId, ownerId).ShouldNotBeNull();
    }

    private sealed class LookupFailingBuilder : IActionCallBuilder
    {
        internal const string Message = "LOOKUP-MARK-3f1c";
        private readonly ActionCallBuilder _builder = new();

        public ActionEntry Build(ActionAttempt attempt) =>
            _builder.Build(attempt with { Texts = () => throw new InvalidOperationException(Message) });

        public ActionRun BuildRun(Guid runId, int ownerId, Guid conversationId, DateTime startedUtc) =>
            _builder.BuildRun(runId, ownerId, conversationId, startedUtc);
    }
}
