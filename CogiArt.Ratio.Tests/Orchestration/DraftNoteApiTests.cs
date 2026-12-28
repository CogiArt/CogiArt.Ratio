// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net.Http.Json;
using System.Text.Json;
using CogiArt.Common.Api.Mcp.Tools;
using CogiArt.Common.Api.McpClient.Store;
using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using ModelContextProtocol.Protocol;
using Shouldly;

namespace CogiArt.Ratio.Tests.Orchestration;

/// <summary>
/// A run's view names the draft a <c>create_draft</c> call of a Dictor connection wrote: the order id from the answer's turn, the
/// address from the owner's stored connection. A question back is told apart and carries no address. Fake app and scripted model only.
/// </summary>
[TestFixture]
[NonParallelizable]
public class DraftNoteApiTests
{
    private const string OrderId = "6f1c2a8e-3b4d-4e5f-9a0b-1c2d3e4f5a6b";
    private const string OtherId = "11111111-2222-4333-8444-555555555555";
    private const string JobId = "0a1b2c3d-4e5f-4a6b-8c7d-9e0f1a2b3c4d";
    private const string Ready = "Ready";
    private const string AskedBack = "AskedBack";
    private const string LookInDictor = "LookInDictor";
    private const string ConnectionsPath = "/api/mcp-client/connections";

    private static readonly string CreateKey = OrchestrationTestBed.Key(FakeAppPeer.CreateDraftTool);

    [Test]
    public async Task A_confirmed_draft_is_named_with_the_address_of_the_stored_connection()
    {
        await using var bed = await StartAsync(Done(OrderId, draft: true, question: null));

        var run = await ConfirmAsync(bed);

        var note = run.GetProperty("drafts").EnumerateArray().Single();
        note.GetProperty("kind").GetString().ShouldBe(Ready);
        note.GetProperty("url").GetString().ShouldBe(new Uri(bed.Peer!.BaseUrl).GetLeftPart(UriPartial.Authority) + "/orders/" + OrderId);
    }

    [Test]
    public async Task A_draft_that_finishes_on_the_job_wait_is_named_too()
    {
        await using var bed = await StartAsync(DictorJobStatusTests.WorkingText(JobId), Done(OrderId, draft: true, question: null));

        var run = await ConfirmAsync(bed);

        run.GetProperty("drafts").EnumerateArray().Single().GetProperty("url").GetString()!.ShouldEndWith("/orders/" + OrderId);
    }

    [Test]
    public async Task A_question_back_is_named_with_the_address_and_without_the_question()
    {
        await using var bed = await StartAsync(Done(OrderId, draft: false, question: "To whom?"));

        var run = await ConfirmAsync(bed);

        var note = run.GetProperty("drafts").EnumerateArray().Single();
        note.GetProperty("kind").GetString().ShouldBe(AskedBack);
        note.GetProperty("url").GetString()!.ShouldEndWith("/orders/" + OrderId);
        run.GetProperty("drafts").GetRawText().ShouldNotContain("To whom");
    }

    [TestCase(true, Ready)]
    [TestCase(false, AskedBack)]
    public async Task A_confirmed_revision_is_named_too(bool draft, string kind)
    {
        await using var bed = await StartAsync(Done(OrderId, draft, question: draft ? null : "To whom?"));

        var run = await ConfirmAsync(bed, OrchestrationTestBed.Key(FakeAppPeer.ReviseDraftTool));

        var note = run.GetProperty("drafts").EnumerateArray().Single();
        note.GetProperty("kind").GetString().ShouldBe(kind);
        note.GetProperty("url").GetString()!.ShouldEndWith("/orders/" + OrderId);
    }

    [Test]
    public async Task A_question_back_without_a_web_address_is_still_told_as_a_question()
    {
        await using var bed = await StartAsync(Done(OrderId, draft: false, question: "To whom?"));
        StoreAnAddressWithoutAWebAddress();

        var run = await ConfirmAsync(bed);

        var note = run.GetProperty("drafts").EnumerateArray().Single();
        note.GetProperty("kind").GetString().ShouldBe(AskedBack);
        note.GetProperty("url").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task A_connection_typed_in_by_hand_gets_no_note_however_it_names_itself(bool draft)
    {
        await using var bed = await StartAsync(Done(OrderId, draft, question: draft ? null : "To whom?"), setupMade: false);

        var run = await ConfirmAsync(bed);

        run.GetProperty("drafts").GetArrayLength().ShouldBe(0);
    }

    [Test]
    public async Task An_app_with_another_server_name_gets_nothing()
    {
        await using var bed = await StartAsync(Done(OrderId, draft: true, question: null), serverName: "some-other-app");

        var run = await ConfirmAsync(bed);

        run.GetProperty("drafts").GetArrayLength().ShouldBe(0);
    }

    [Test]
    public async Task An_answer_without_an_order_in_its_turn_gets_nothing()
    {
        await using var bed = await StartAsync("done " + OrderId);

        var run = await ConfirmAsync(bed);

        run.GetProperty("drafts").GetArrayLength().ShouldBe(0);
    }

    [Test]
    public async Task A_declined_call_gets_nothing()
    {
        await using var bed = await StartAsync(Done(OrderId, draft: true, question: null));
        ScriptCall(bed);
        var waiting = await bed.RunAsync("Write it.");

        var run = await bed.DecideAndSettleAsync(
            waiting.GetProperty("id").GetGuid(), waiting.GetProperty("pending")[0].GetProperty("id").GetGuid(), "Decline");

        run.GetProperty("drafts").GetArrayLength().ShouldBe(0);
    }

    [Test]
    public async Task A_cut_answer_is_told_as_done_to_read_in_the_app_and_gets_no_note()
    {
        await using var bed = await StartAsync(McpResultCap.Cut(Done(OrderId, draft: true, question: null, body: new string('a', 70_000))));

        var run = await ConfirmAsync(bed);

        run.GetProperty("drafts").GetArrayLength().ShouldBe(0);
        run.GetProperty("callNotices").EnumerateArray().Single().GetProperty("kind").GetString()
            .ShouldBe(nameof(CallNoticeKind.DoneReadInApp));
    }

    [TestCase("{\"code\":\"failed\"}", true)]
    [TestCase("{\"status\":\"finished\"}", false)]
    public async Task A_job_with_an_unknown_end_gets_no_note(string afterJob, bool isError)
    {
        await using var bed = await StartAsync(DictorJobStatusTests.WorkingText(JobId));
        bed.Peer!.OnCall = request => request.Name == FakeAppPeer.GetWritingResultTool
            ? new CallToolResult { IsError = isError, Content = [new TextContentBlock { Text = afterJob }] }
            : FakeAppPeer.Text(DictorJobStatusTests.WorkingText(JobId));

        var run = await ConfirmAsync(bed);

        run.GetProperty("drafts").GetArrayLength().ShouldBe(0);
        run.GetProperty("callNotices").EnumerateArray().Single().GetProperty("kind").GetString()
            .ShouldBe(nameof(CallNoticeKind.OutcomeUnknown));
    }

    [Test]
    public async Task A_job_still_running_at_the_wait_cap_says_where_to_look()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(new Dictionary<string, string?>
        {
            ["Orchestration:JobWaitPauseMilliseconds"] = "0",
            ["Orchestration:MaxJobWaitCalls"] = "1",
        });
        bed.Peer!.OnCall = _ => FakeAppPeer.Text(DictorJobStatusTests.WorkingText(JobId));

        ShouldOnlySayWhereToLook(await ConfirmAsync(bed));
    }

    [Test]
    public async Task A_job_Ratio_may_no_longer_ask_about_says_where_to_look()
    {
        await using var bed = await StartAsync(DictorJobStatusTests.WorkingText(JobId));
        bed.Peer!.OnCall = _ =>
        {
            SetResultToolPolicy(McpClientToolPolicy.Confirm);
            return FakeAppPeer.Text(DictorJobStatusTests.WorkingText(JobId));
        };

        ShouldOnlySayWhereToLook(await ConfirmAsync(bed));
    }

    [Test]
    public async Task A_running_job_without_a_result_tool_says_where_to_look()
    {
        await using var bed = await StartAsync(DictorJobStatusTests.WorkingText(JobId));
        SetResultToolPolicy(McpClientToolPolicy.Off);

        ShouldOnlySayWhereToLook(await ConfirmAsync(bed));
        bed.Peer!.CallsOf(FakeAppPeer.GetWritingResultTool).ShouldBe(0);
    }

    [Test]
    public async Task A_cut_done_answer_without_a_result_tool_says_where_to_look()
    {
        await using var bed = await StartAsync(McpResultCap.Cut(Done(OrderId, draft: true, question: null, body: new string('a', 70_000))));
        SetResultToolPolicy(McpClientToolPolicy.Off);

        ShouldOnlySayWhereToLook(await ConfirmAsync(bed));
    }

    [Test]
    public async Task A_stored_address_without_a_web_address_says_where_to_look()
    {
        await using var bed = await StartAsync(Done(OrderId, draft: true, question: null));
        StoreAnAddressWithoutAWebAddress();

        ShouldOnlySayWhereToLook(await ConfirmAsync(bed));
    }

    [Test]
    public async Task The_address_goes_and_the_sentence_stays_when_the_connection_is_removed()
    {
        await using var bed = await StartAsync(Done(OrderId, draft: true, question: null));
        var run = await ConfirmAsync(bed);

        (await bed.Client.DeleteAsync($"{ConnectionsPath}/{await ConnectionIdAsync(bed)}")).IsSuccessStatusCode.ShouldBeTrue();

        ShouldOnlySayWhereToLook(await bed.ReadAsync(run.GetProperty("id").GetGuid()));
    }

    [Test]
    public async Task The_address_goes_and_the_sentence_stays_when_the_connection_gets_another_address()
    {
        await using var bed = await StartAsync(Done(OrderId, draft: true, question: null));
        var run = await ConfirmAsync(bed);

        var changed = await bed.Client.PutAsJsonAsync(
            $"{ConnectionsPath}/{await ConnectionIdAsync(bed)}/endpoint",
            new { baseUrl = bed.Peer!.BaseUrl.Replace("127.0.0.1", "localhost"), token = FakeAppPeer.Token });

        changed.IsSuccessStatusCode.ShouldBeTrue(await changed.Content.ReadAsStringAsync());
        ShouldOnlySayWhereToLook(await bed.ReadAsync(run.GetProperty("id").GetGuid()));
    }

    [TestCase("""{"untrustedExternalContent":true,"data":{"status":"done","status":"done"}}""", true)]
    [TestCase("""{"untrustedExternalContent":true,"data":{"status":"done"},"data":{"status":"done"}}""", true)]
    [TestCase("""{"untrustedExternalContent":true,"data":{"status":"\ud800"}}""", false)]
    public async Task An_unreadable_answer_leaves_the_run_answered_and_says_where_to_look_when_it_is_withheld(string answer, bool withheld)
    {
        await using var bed = await StartAsync(answer);

        var run = await ConfirmAsync(bed);

        run.GetProperty("status").GetString().ShouldBe(nameof(OrchestrationRunStatus.Answered));
        if (withheld)
        {
            ShouldOnlySayWhereToLook(run);
        }
        else
        {
            run.GetProperty("drafts").GetArrayLength().ShouldBe(0);
        }
    }

    private static async Task<OrchestrationTestBed> StartAsync(
        string answer, string? afterJob = null, string serverName = FakeAppPeer.ServerName, bool setupMade = true)
    {
        var bed = await OrchestrationTestBed.StartAsync(
            new Dictionary<string, string?> { ["Orchestration:JobWaitPauseMilliseconds"] = "0" }, peerServerName: serverName,
            setupMade: setupMade);
        bed.Peer!.OnCall = request => FakeAppPeer.Text(
            afterJob is not null && request.Name == FakeAppPeer.GetWritingResultTool ? afterJob : answer);
        return bed;
    }

    private static void ShouldOnlySayWhereToLook(JsonElement run)
    {
        var note = run.GetProperty("drafts").EnumerateArray().Single();
        note.GetProperty("kind").GetString().ShouldBe(LookInDictor);
        note.GetProperty("url").ValueKind.ShouldBe(JsonValueKind.Null);
        run.GetProperty("callNotices").GetArrayLength().ShouldBe(0);
    }

    private static void SetResultToolPolicy(McpClientToolPolicy policy)
    {
        using var context = TestDatabase.CreateContext();
        context.Set<McpClientTool>().Where(tool => tool.Name == FakeAppPeer.GetWritingResultTool)
            .ExecuteUpdate(set => set.SetProperty(tool => tool.Policy, policy));
    }

    /// <summary>As if the setup itself had stored it: an address changed by hand is no longer a setup's connection.</summary>
    private static void StoreAnAddressWithoutAWebAddress()
    {
        using var context = TestDatabase.CreateContext();
        context.Set<McpClientConnection>().ExecuteUpdate(set => set
            .SetProperty(connection => connection.BaseUrl, connection => connection.BaseUrl + "/")
            .SetProperty(connection => connection.SetupBaseUrl, connection => connection.BaseUrl + "/"));
    }

    private static void ScriptCall(OrchestrationTestBed bed, string? key = null)
    {
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(key ?? CreateKey, new { text = "about " + OtherId, orderId = OtherId }));
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text("Done, see order " + OtherId));
    }

    private static async Task<JsonElement> ConfirmAsync(OrchestrationTestBed bed, string? key = null)
    {
        ScriptCall(bed, key);
        var waiting = await bed.RunAsync("Write it.");
        return await bed.DecideAndSettleAsync(
            waiting.GetProperty("id").GetGuid(), waiting.GetProperty("pending")[0].GetProperty("id").GetGuid(), "Approve");
    }

    private static async Task<Guid> ConnectionIdAsync(OrchestrationTestBed bed) =>
        JsonDocument.Parse(await bed.Client.GetStringAsync(ConnectionsPath)).RootElement[0].GetProperty("id").GetGuid();

    private static string Done(string orderId, bool draft, string? question, string body = "text") => JsonSerializer.Serialize(new
    {
        untrustedExternalContent = true,
        notice = "data",
        data = new { status = "done", turn = new { orderId, state = "Open", round = 1, question, draft = draft ? new { body, insertedValues = false } : null } },
    });
}
