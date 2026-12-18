// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using System.Text.Json.Nodes;
using Klacks.Common.Api.McpClient.Run;
using Klacks.Common.Api.McpClient.Store;
using Klacks.Regista.Api.Application.Orchestration;
using Klacks.Regista.Api.Domain.Constants;
using Shouldly;

namespace Klacks.Regista.Tests.Orchestration;

/// <summary>
/// The loop waits for a Pennino job only when the job tool's result really says "working" with a GUID job id, and only for a job tool
/// of a connection whose server name is Pennino's and whose result tool is offered as Allowed and read-only.
/// </summary>
[TestFixture]
public class PenninoJobStatusTests
{
    private static readonly Guid JobId = Guid.Parse("6f1c2a8e-3b4d-4e5f-9a0b-1c2d3e4f5a6b");

    [Test]
    public void A_working_answer_inside_Pennino_frame_gives_the_job_id()
    {
        PenninoJobStatus.WorkingJobId(Result(WorkingText(JobId.ToString()))).ShouldBe(JobId);
    }

    [TestCase("{\"untrustedExternalContent\":true,\"data\":{\"status\":\"done\",\"jobId\":\"6f1c2a8e-3b4d-4e5f-9a0b-1c2d3e4f5a6b\"}}")]
    [TestCase("{\"untrustedExternalContent\":true,\"data\":{\"status\":\"working\",\"jobId\":\"../../etc\"}}")]
    [TestCase("{\"untrustedExternalContent\":true,\"data\":{\"status\":\"working\"}}")]
    [TestCase("working 6f1c2a8e-3b4d-4e5f-9a0b-1c2d3e4f5a6b")]
    public void Anything_else_is_not_working(string text)
    {
        PenninoJobStatus.WorkingJobId(Result(text)).ShouldBeNull();
    }

    [Test]
    public void A_refused_or_failed_call_is_not_working()
    {
        PenninoJobStatus.WorkingJobId(Result(WorkingText(JobId.ToString()), McpClientCallOutcome.ToolError)).ShouldBeNull();
    }

    [Test]
    public void Only_a_Pennino_connection_with_an_allowed_read_only_result_tool_gets_a_wait_key()
    {
        var connection = new McpClientConnectionState(Guid.NewGuid(), "pen", "Pen", true, McpClientConnectionStatus.Ok, false, 2, 0);
        var catalog = new McpClientCatalog(
            [
                Tool(connection.ConnectionId, PenninoJobProtocol.CreateDraft, McpClientToolPolicy.Confirm, readOnly: false),
                Tool(connection.ConnectionId, PenninoJobProtocol.GetWritingResult, McpClientToolPolicy.Allowed, readOnly: true),
            ],
            [connection]);
        var pennino = KnownAppConnections.From([ConnectionNoticesTests.Summary(connection, RegistaKnownApps.PenninoServerName)]);

        OrchestrationToolset.From(catalog, pennino).JobWaitKey("pen__create_draft").ShouldBe("pen__get_writing_result");
        OrchestrationToolset.From(catalog, pennino).JobWaitKey("pen__get_writing_result").ShouldBe("pen__get_writing_result");
        OrchestrationToolset.From(catalog, KnownAppConnections.None).JobWaitKey("pen__create_draft").ShouldBeNull();

        var confirmOnly = new McpClientCatalog(
            [
                Tool(connection.ConnectionId, PenninoJobProtocol.CreateDraft, McpClientToolPolicy.Confirm, readOnly: false),
                Tool(connection.ConnectionId, PenninoJobProtocol.GetWritingResult, McpClientToolPolicy.Confirm, readOnly: true),
            ],
            [connection]);
        OrchestrationToolset.From(confirmOnly, pennino).JobWaitKey("pen__create_draft").ShouldBeNull();
    }

    internal static string WorkingText(string jobId) =>
        "{\"untrustedExternalContent\":true,\"notice\":\"data\",\"data\":{\"status\":\"working\",\"jobId\":\"" + jobId + "\",\"retryAfterSeconds\":10}}";

    private static McpClientCallResult Result(string text, McpClientCallOutcome outcome = McpClientCallOutcome.Ok) =>
        new(outcome, new JsonObject { ["untrustedExternalContent"] = true, ["truncated"] = false, ["data"] = new JsonArray(text) }, null, "text");

    private static McpClientToolDescriptor Tool(Guid connectionId, string name, McpClientToolPolicy policy, bool readOnly) =>
        new("pen__" + name, connectionId, "Pen", name, null, "d", JsonDocument.Parse("{}").RootElement.Clone(), policy, readOnly);
}
