// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Llm.Providers;
using CogiArt.Ratio.Api.Application.Actions;
using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Protocol;
using Shouldly;

namespace CogiArt.Ratio.Tests.Orchestration;

/// <summary>
/// No content in the record: markers planted in the owner's speech, pasted text, argument values, results, answers, an invented
/// function name, an invented argument name, the connection's name, a job's number and a server's error body reach neither of the
/// three tables nor the log, also when building or storing the rows fails; and such a failure never stops or changes a run.
/// </summary>
[TestFixture]
[NonParallelizable]
public class ActionRecordContentApiTests
{
    private const string Speech = "CANARY-SPEECH-91a1";
    private const string Pasted = "CANARY-PASTED-92b2";
    private const string Argument = "CANARY-ARGUMENT-93c3";
    private const string Result = "CANARY-RESULT-94d4";
    private const string Answer = "CANARY-ANSWER-95e5";
    private const string Function = "canary_function_96f6";
    private const string Key = "canary_key_97a7";
    private const string Connection = "CANARY-CONNECTION-98b8";
    private const string Failure = "CANARY-FAILURE-99c9";
    private const string ToolFailure = "CANARY-TOOL-ERROR-90d0";
    private const string JobId = "7c9e6679-7425-40de-944b-e07fc1f90ae7";
    private static readonly string[] Markers =
        [Speech, Pasted, Argument, Result, Answer, Function, Key, Connection, Failure, ToolFailure, JobId, FakeAppPeer.ServerErrorBody];

    private const int StatusCodeServerError = 500;
    private static readonly Dictionary<string, string?> LogEverything = new()
    {
        ["Logging:LogLevel:Default"] = nameof(LogLevel.Trace),
        ["Logging:LogLevel:Microsoft.EntityFrameworkCore"] = nameof(LogLevel.Trace),
    };
    private static readonly string ListKey = OrchestrationTestBed.Key(FakeAppPeer.ListTool);

    [Test]
    public async Task No_content_reaches_the_tables_or_the_log()
    {
        using var logs = new CapturingLoggerProvider();
        await using var bed = await StartAsync(logs);
        await RenameConnectionAsync();

        await RunEveryKindAsync(bed);

        var rows = await ActionRecordRows.DumpAsync();
        (await ActionRecordRows.CallsAsync()).Count.ShouldBe(7);
        ShouldHoldNoMarker(rows);
        ShouldHoldNoMarker(logs.AllText);
        logs.AllText.ShouldContain("Orchestration run");
        logs.AllText.ShouldContain("INSERT INTO action_calls", Case.Insensitive, "the database's commands are logged too");
        foreach (var planted in new[] { Speech, Pasted, Argument, Result, Function, Key, ToolFailure })
        {
            bed.Llm.AllText.ShouldContain(planted, Case.Insensitive);
        }
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task A_failing_record_does_not_stop_the_run_and_is_logged_by_type_only(bool failsWhileBuilding)
    {
        using var logs = new CapturingLoggerProvider();
        await using var bed = await StartAsync(logs, collection =>
        {
            collection.RemoveAll<IActionCallBuilder>();
            collection.AddSingleton<IActionCallBuilder>(new FailingBuilder(failsWhileBuilding));
        });
        bed.Peer!.OnCall = _ => FakeAppPeer.Text(Result);
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(ListKey, new { filter = Argument }));
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text(Answer));

        var view = await bed.RunAsync(Speech);
        await bed.IdleAsync();

        view.GetProperty("status").GetString().ShouldBe(nameof(OrchestrationRunStatus.Answered));
        view.GetRawText().ShouldContain(Answer);
        bed.Peer.CallsOf(FakeAppPeer.ListTool).ShouldBe(1);
        (await ActionRecordRows.DumpAsync()).ShouldBeEmpty();
        logs.AllText.ShouldContain("could not be " + (failsWhileBuilding ? "recorded" : "stored") + " (InvalidOperationException)");
        ShouldHoldNoMarker(logs.AllText);
    }

    private static Task<OrchestrationTestBed> StartAsync(CapturingLoggerProvider logs, Action<IServiceCollection>? services = null) =>
        OrchestrationTestBed.StartAsync(LogEverything, services: collection =>
        {
            collection.AddSingleton<ILoggerProvider>(logs);
            services?.Invoke(collection);
        });

    /// <summary>A tool error carrying its own marker for the read that asks for one, else the result marker.</summary>
    private static CallToolResult AnswerOfRead(CallToolRequestParams request) =>
        request.Arguments?.Values.Any(value => value.ToString() == ToolFailure) == true
            ? new CallToolResult { IsError = true, Content = [new TextContentBlock { Text = ToolFailure }] }
            : FakeAppPeer.Text(Result);

    private static async Task RunEveryKindAsync(OrchestrationTestBed bed)
    {
        bed.Peer!.OnCall = request => request.Name == FakeAppPeer.CreateDraftTool
            ? FakeAppPeer.Text(DictorJobStatusTests.WorkingText(JobId))
            : request.Name == FakeAppPeer.GetWritingResultTool
                ? DictorJobEndApiTests.Framed("done", "Open", Result)
                : AnswerOfRead(request);
        bed.Llm.Steps.Enqueue(_ => Round(
            ScriptedLlm.Call(Function, new { a = Argument }),
            ScriptedLlm.Call(ListKey, new Dictionary<string, string> { ["filter"] = Argument, [Key] = Argument })));
        bed.Llm.Steps.Enqueue(_ => Round(
            ScriptedLlm.Call(ListKey, new { filter = Result }), ScriptedLlm.Call(ListKey, new { filter = Speech })));
        bed.Llm.Steps.Enqueue(_ =>
        {
            bed.Peer.CallStatus = StatusCodeServerError;
            return ScriptedLlm.Call(ListKey, new { filter = Pasted });
        });
        bed.Llm.Steps.Enqueue(_ =>
        {
            bed.Peer.CallStatus = null;
            return ScriptedLlm.Call(ListKey, new { filter = ToolFailure });
        });
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(OrchestrationTestBed.Key(FakeAppPeer.CreateDraftTool), new { text = Argument }));
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text(Answer));

        var waiting = await bed.RunSegmentsAsync([OrchestrationTestBed.Speech(Speech), OrchestrationTestBed.Pasted(Pasted)]);
        var pendingId = waiting.GetProperty("pending").EnumerateArray().Single().GetProperty("id").GetGuid();
        var view = await bed.DecideAndSettleAsync(waiting.GetProperty("id").GetGuid(), pendingId, "Approve");
        view.GetProperty("status").GetString().ShouldBe(nameof(OrchestrationRunStatus.Answered));
        await bed.IdleAsync();
    }

    private static LLMProviderResponse Round(params LLMProviderResponse[] calls)
    {
        var round = calls[0];
        round.FunctionCalls.AddRange(calls.Skip(1).SelectMany(call => call.FunctionCalls));
        return round;
    }

    private static async Task RenameConnectionAsync()
    {
        await using var context = TestDatabase.CreateContext();
        (await context.Database.ExecuteSqlRawAsync("UPDATE mcp_client_connection SET name = {0}", Connection)).ShouldBe(1);
    }

    private static void ShouldHoldNoMarker(string text)
    {
        foreach (var marker in Markers)
        {
            text.ShouldNotContain(marker, Case.Insensitive);
        }
    }

    private sealed class FailingBuilder(bool whileBuilding) : IActionCallBuilder
    {
        private readonly ActionCallBuilder _builder = new();

        public ActionEntry Build(ActionAttempt attempt) =>
            whileBuilding ? throw new InvalidOperationException(Failure) : _builder.Build(attempt);

        public ActionRun BuildRun(Guid runId, int ownerId, Guid conversationId, DateTime startedUtc) =>
            throw new InvalidOperationException(Failure);
    }
}
