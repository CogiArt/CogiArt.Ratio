// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;
using CogiArt.Ratio.Api.Application.Orchestration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Shouldly;

namespace CogiArt.Ratio.Tests.Orchestration;

/// <summary>
/// A marked entry of Dictor's order list end to end: the run goes on with the rest of the list, and the marked content is in no request
/// to a model, not in the run's view, not in the conversation list and in no log line that passes the host's filters, also when the list
/// cannot be split. The list is split for a Dictor connection only, for a read that ran at once and for one the owner allowed.
/// </summary>
[TestFixture]
[NonParallelizable]
public class DraftListWithholdingApiTests
{
    private const string ConversationsPath = "/api/conversations";
    private const string RunLogStart = "Orchestration run ";
    private static readonly string ReadKey = OrchestrationTestBed.Key(FakeAppPeer.ListDraftsTool);
    private static readonly Dictionary<string, string?> LogEverything = new() { ["Logging:LogLevel:Default"] = nameof(LogLevel.Trace) };

    [Test]
    public async Task Only_the_marked_entry_is_kept_from_the_model()
    {
        using var logs = new CapturingLoggerProvider();
        await using var bed = await StartAsync(logs);

        var run = await ListAsync(bed, DraftListSample.OneMarkedBetweenTwo());

        var message = bed.Llm.Requests[1].Message;
        message.ShouldContain(string.Format(CultureInfo.InvariantCulture, OrchestrationTexts.ListEntriesWithheld, 1));
        message.ShouldContain(OrchestrationTexts.ListEntryWithheld);
        message.ShouldContain(DraftListSample.Subject(DraftListSample.FirstOrder));
        message.ShouldContain(DraftListSample.MarkedOrder);
        message.ShouldContain(DraftListSample.Subject(DraftListSample.LastOrder));
        var line = run.GetProperty("calls").EnumerateArray().Single();
        line.GetProperty("kind").GetString().ShouldBe(nameof(CallLineKind.PartlyWithheld));
        line.GetRawText().ShouldNotContain(DraftListSample.MarkedOrder);
        await ShouldBeNowhereAsync(bed, run, logs);
    }

    [Test]
    public async Task A_broken_list_is_withheld_and_logs_nothing_of_it()
    {
        using var logs = new CapturingLoggerProvider();
        await using var bed = await StartAsync(logs);

        var run = await ListAsync(bed, DraftListSample.OneMarkedBetweenTwo()[..^2]);

        var message = bed.Llm.Requests[1].Message;
        message.ShouldContain(OrchestrationTexts.InsertedValuesWithheld);
        message.ShouldNotContain(DraftListSample.FirstOrder);
        run.GetProperty("calls").EnumerateArray().Single().GetProperty("kind").GetString().ShouldBe(nameof(CallLineKind.Withheld));
        await ShouldBeNowhereAsync(bed, run, logs);
    }

    [Test]
    public async Task The_same_list_of_another_app_is_withheld_as_a_whole()
    {
        using var logs = new CapturingLoggerProvider();
        await using var bed = await StartAsync(logs, serverName: "another-app", reachesOutside: true);
        Script(bed, DraftListSample.OneMarkedBetweenTwo());
        var waiting = await bed.RunSegmentsAsync([OrchestrationTestBed.Speech("Which drafts are there?"), OrchestrationTestBed.Pasted("A mail")]);
        var pendingId = waiting.GetProperty("pending").EnumerateArray().Single().GetProperty("id").GetGuid();
        var run = await bed.DecideAndSettleAsync(waiting.GetProperty("id").GetGuid(), pendingId, "Approve");

        var message = bed.Llm.Requests[1].Message;
        message.ShouldContain(OrchestrationTexts.InsertedValuesWithheld);
        message.ShouldNotContain(DraftListSample.FirstOrder);
        run.GetProperty("calls").EnumerateArray().Single().GetProperty("kind").GetString().ShouldBe(nameof(CallLineKind.Withheld));
        await ShouldBeNowhereAsync(bed, await bed.MemorySettledAsync(run.GetProperty("id").GetGuid()), logs);
    }

    [TestCase(FakeAppPeer.ServerName, true)]
    [TestCase("another-app", false)]
    public async Task A_list_the_owner_allowed_with_a_click_is_split_for_dictor_only(string serverName, bool split)
    {
        using var logs = new CapturingLoggerProvider();
        await using var bed = await StartAsync(logs, serverName, reachesOutside: true);
        Script(bed, DraftListSample.OneMarkedBetweenTwo());
        var waiting = await bed.RunSegmentsAsync([OrchestrationTestBed.Speech("Which drafts are there?"), OrchestrationTestBed.Pasted("A mail")]);
        var pendingId = waiting.GetProperty("pending").EnumerateArray().Single().GetProperty("id").GetGuid();
        bed.Peer!.CallsOf(FakeAppPeer.ListDraftsTool).ShouldBe(0);

        var run = await bed.DecideAndSettleAsync(waiting.GetProperty("id").GetGuid(), pendingId, "Approve");

        bed.Peer.CallsOf(FakeAppPeer.ListDraftsTool).ShouldBe(1);
        var message = bed.Llm.Requests[1].Message;
        message.Contains(DraftListSample.Subject(DraftListSample.FirstOrder), StringComparison.Ordinal).ShouldBe(split);
        message.Contains(OrchestrationTexts.ListEntryWithheld, StringComparison.Ordinal).ShouldBe(split);
        message.Contains(OrchestrationTexts.InsertedValuesWithheld, StringComparison.Ordinal).ShouldBe(!split);
        run.GetProperty("calls").EnumerateArray().Single().GetProperty("kind").GetString()
            .ShouldBe(split ? nameof(CallLineKind.PartlyWithheld) : nameof(CallLineKind.Withheld));
        await ShouldBeNowhereAsync(bed, await bed.MemorySettledAsync(run.GetProperty("id").GetGuid()), logs);
    }

    private static Task<OrchestrationTestBed> StartAsync(
        CapturingLoggerProvider logs, string serverName = FakeAppPeer.ServerName, bool reachesOutside = false) =>
        OrchestrationTestBed.StartAsync(
            LogEverything, peerServerName: serverName, services: collection => collection.AddSingleton<ILoggerProvider>(logs),
            reachesOutside: reachesOutside);

    private static void Script(OrchestrationTestBed bed, string answer)
    {
        bed.Peer!.OnCall = _ => FakeAppPeer.Text(answer);
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(ReadKey));
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text("These are your drafts."));
    }

    private static async Task<JsonElement> ListAsync(OrchestrationTestBed bed, string answer)
    {
        Script(bed, answer);
        var run = await bed.RunAsync("Which drafts are there?");
        run.GetProperty("status").GetString().ShouldBe(nameof(OrchestrationRunStatus.Answered));
        return await bed.MemorySettledAsync(run.GetProperty("id").GetGuid());
    }

    private static async Task ShouldBeNowhereAsync(OrchestrationTestBed bed, JsonElement run, CapturingLoggerProvider logs)
    {
        var conversations = await bed.Client.GetStringAsync(ConversationsPath);
        logs.AllText.ShouldContain(RunLogStart);
        foreach (var text in new[] { bed.Llm.AllText, bed.PassLlm.AllText, run.GetRawText(), conversations, logs.AllText })
        {
            text.ShouldNotContain(DraftListSample.Secret);
            text.ShouldNotContain(DraftListSample.MarkedDraft);
            text.ShouldNotContain(DraftListSample.MarkedState);
        }
    }
}
