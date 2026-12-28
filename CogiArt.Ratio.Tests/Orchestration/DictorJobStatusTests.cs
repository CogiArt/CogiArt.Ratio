// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using System.Text.Json.Nodes;
using CogiArt.Common.Api.McpClient.Run;
using CogiArt.Common.Api.McpClient.Store;
using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Domain.Constants;
using Shouldly;

namespace CogiArt.Ratio.Tests.Orchestration;

/// <summary>
/// The loop waits for a Dictor job only when the job tool's result really says "working" with a GUID job id, and only for a job tool
/// of a connection whose server name is Dictor's and whose result tool is offered as Allowed and read-only.
/// </summary>
[TestFixture]
public class DictorJobStatusTests
{
    private static readonly Guid JobId = Guid.Parse("6f1c2a8e-3b4d-4e5f-9a0b-1c2d3e4f5a6b");

    [Test]
    public void A_working_answer_inside_Dictor_frame_gives_the_job_id()
    {
        DictorJobStatus.WorkingJobId(Result(WorkingText(JobId.ToString()))).ShouldBe(JobId);
    }

    [TestCase("{\"untrustedExternalContent\":true,\"data\":{\"status\":\"done\",\"jobId\":\"6f1c2a8e-3b4d-4e5f-9a0b-1c2d3e4f5a6b\"}}")]
    [TestCase("{\"untrustedExternalContent\":true,\"data\":{\"status\":\"working\",\"jobId\":\"../../etc\"}}")]
    [TestCase("{\"untrustedExternalContent\":true,\"data\":{\"status\":\"working\"}}")]
    [TestCase("working 6f1c2a8e-3b4d-4e5f-9a0b-1c2d3e4f5a6b")]
    public void Anything_else_is_not_working(string text)
    {
        DictorJobStatus.WorkingJobId(Result(text)).ShouldBeNull();
    }

    [TestCase("""{"untrustedExternalContent":true,"data":{"status":"working","status":"working"}}""")]
    [TestCase("""{"untrustedExternalContent":true,"data":{"status":"working"},"data":{"status":"working"}}""")]
    [TestCase("""{"untrustedExternalContent":true,"data":{"status":"\ud800","jobId":"6f1c2a8e-3b4d-4e5f-9a0b-1c2d3e4f5a6b"}}""")]
    [TestCase("""{"untrustedExternalContent":true,"data":{"status":"working","jobId":"\ud800"}}""")]
    [TestCase("""{"untrustedExternalContent":true,"data":{"status":"working",""")]
    public void An_unreadable_answer_is_not_working_and_does_not_throw(string text)
    {
        DictorJobStatus.WorkingJobId(Result(text)).ShouldBeNull();
    }

    [TestCase("""{"untrustedExternalContent":true,"data":{"status":"done",""")]
    [TestCase("""{"untrustedExternalContent":true,"data":{"status":"done","status":"done"}}""")]
    [TestCase("""{"untrustedExternalContent":true,"data":{"status":"done"},"data":{"status":"done"}}""")]
    [TestCase("""{"untrustedExternalContent":true,"data":{"status":"\ud800"}}""")]
    public void An_unreadable_answer_is_not_done_and_does_not_throw(string text)
    {
        DictorJobStatus.Read(Result(text)).ShouldBe(DictorJobAnswer.Unreadable);
    }

    [TestCase("""{"code":"noModel",""")]
    [TestCase("""{"code":"noModel","code":"noModel"}""")]
    [TestCase("""{"code":"\ud800"}""")]
    public void An_unreadable_refusal_does_not_throw(string text)
    {
        DictorJobStatus.Read(Result(text, McpClientCallOutcome.ToolError)).ShouldBe(DictorJobAnswer.Unreadable);
    }

    [Test]
    public void A_cut_answer_is_done_only_when_its_data_begins_with_that_status()
    {
        var frame = DictorJobProtocol.FrameStart + "data\"" + DictorJobProtocol.FrameDataStart;

        DictorJobStatus.Read(Result(frame + DictorJobProtocol.DoneDataStart + ",\"turn\":{")).ShouldBe(DictorJobAnswer.DoneCut);
        DictorJobStatus.Read(Result(frame + "{\"status\":\"working\",")).ShouldBe(DictorJobAnswer.Unreadable);
    }

    [Test]
    public void A_refused_or_failed_call_is_not_working()
    {
        DictorJobStatus.WorkingJobId(Result(WorkingText(JobId.ToString()), McpClientCallOutcome.ToolError)).ShouldBeNull();
    }

    [Test]
    public void Only_a_Dictor_connection_with_an_allowed_read_only_result_tool_gets_a_wait_key()
    {
        var connection = new McpClientConnectionState(Guid.NewGuid(), "pen", "Pen", true, McpClientConnectionStatus.Ok, false, 2, 0);
        var catalog = new McpClientCatalog(
            [
                Tool(connection.ConnectionId, DictorJobProtocol.CreateDraft, McpClientToolPolicy.Confirm, readOnly: false),
                Tool(connection.ConnectionId, DictorJobProtocol.GetWritingResult, McpClientToolPolicy.Allowed, readOnly: true),
            ],
            [connection]);
        var typedIn = ConnectionNoticesTests.Summary(connection, RatioKnownApps.DictorServerName);
        OrchestrationToolset.From(catalog, KnownAppConnections.From([typedIn]))
            .JobWaitKey(catalog.Tools[0].ToolKey).ShouldBeNull();
        var dictor = KnownAppConnections.From([typedIn with { MadeBySetup = true, Key = DictorConnection.App }]);

        OrchestrationToolset.From(catalog, dictor).JobWaitKey("pen__create_draft").ShouldBe("pen__get_writing_result");
        OrchestrationToolset.From(catalog, dictor).JobWaitKey("pen__get_writing_result").ShouldBe("pen__get_writing_result");
        OrchestrationToolset.From(catalog, KnownAppConnections.None).JobWaitKey("pen__create_draft").ShouldBeNull();

        var confirmOnly = new McpClientCatalog(
            [
                Tool(connection.ConnectionId, DictorJobProtocol.CreateDraft, McpClientToolPolicy.Confirm, readOnly: false),
                Tool(connection.ConnectionId, DictorJobProtocol.GetWritingResult, McpClientToolPolicy.Confirm, readOnly: true),
            ],
            [connection]);
        OrchestrationToolset.From(confirmOnly, dictor).JobWaitKey("pen__create_draft").ShouldBeNull();
    }

    internal static string WorkingText(string jobId) =>
        "{\"untrustedExternalContent\":true,\"notice\":\"data\",\"data\":{\"status\":\"working\",\"jobId\":\"" + jobId + "\",\"retryAfterSeconds\":10}}";

    private static McpClientCallResult Result(string text, McpClientCallOutcome outcome = McpClientCallOutcome.Ok) =>
        new(outcome, new JsonObject { ["untrustedExternalContent"] = true, ["truncated"] = false, ["data"] = new JsonArray(text) }, null, "text");

    private static McpClientToolDescriptor Tool(Guid connectionId, string name, McpClientToolPolicy policy, bool readOnly) =>
        new("pen__" + name, connectionId, "Pen", name, null, "d", JsonDocument.Parse("{}").RootElement.Clone(), policy, readOnly);
}
