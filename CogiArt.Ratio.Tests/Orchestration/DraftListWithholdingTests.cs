// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Nodes;
using CogiArt.Common.Api.Mcp.Tools;
using CogiArt.Common.Api.McpClient.Run;
using CogiArt.Ratio.Api.Application.Orchestration;
using ModelContextProtocol.Protocol;
using Shouldly;

namespace CogiArt.Ratio.Tests.Orchestration;

/// <summary>
/// Characterization of hard rule 3 on a list: when one entry of a draft list carries <c>insertedValues: true</c>, the model gets
/// none of the list. The entry shape is the writing app's order summary as read from its source; a marked entry there already
/// comes without subject and open question. This documents the behaviour, it does not ask for it.
/// </summary>
[TestFixture]
public class DraftListWithholdingTests
{
    private const string Function = "app__list_drafts";
    private const string ListTool = "list_drafts";
    private const string MarkedOrder = "order-marked";
    private const int LibraryDefaultMaxResultChars = 32_000;
    private static readonly string[] UnmarkedOrders = ["order-plain-1", "order-plain-2"];

    [Test]
    public void One_entry_with_inserted_values_withholds_the_whole_list()
    {
        var frame = ListFrame(oneMarked: true);
        frame[McpClientResultFrame.TruncatedKey]!.GetValue<bool>().ShouldBeFalse();

        var forModel = ForModel(frame);

        forModel[ToolResultForModel.OutcomeKey]!.GetValue<string>().ShouldBe(ToolResultForModel.WithheldOutcome);
        forModel[ToolResultForModel.TextKey]!.GetValue<string>().ShouldBe(OrchestrationTexts.InsertedValuesWithheld);
        forModel.ContainsKey(ToolResultForModel.ResultKey).ShouldBeFalse();
        var all = forModel.ToJsonString();
        foreach (var order in UnmarkedOrders.Append(MarkedOrder))
        {
            all.ShouldNotContain(order);
        }
    }

    [Test]
    public void The_same_list_without_a_mark_reaches_the_model()
    {
        var all = ForModel(ListFrame(oneMarked: false)).ToJsonString();

        foreach (var order in UnmarkedOrders.Append(MarkedOrder))
        {
            all.ShouldContain(order);
        }
    }

    private static JsonObject ForModel(JsonObject frame) =>
        ToolResultForModel.Of(Function, new McpClientCallResult(McpClientCallOutcome.Ok, frame, null, string.Empty));

    private static JsonObject ListFrame(bool oneMarked)
    {
        var list = new JsonArray(
            Entry(UnmarkedOrders[0], inserted: false), Entry(MarkedOrder, oneMarked), Entry(UnmarkedOrders[1], inserted: false));
        var text = McpUntrustedFrame.Wrap(list).ToJsonString();
        var result = new CallToolResult { Content = [new TextContentBlock { Text = text }] };
        return McpClientResultFrame.Build(result, OrchestrationTestBed.ConnectionName, ListTool, "untrusted", LibraryDefaultMaxResultChars);
    }

    private static JsonNode Entry(string orderId, bool inserted) => new JsonObject
    {
        ["orderId"] = orderId,
        ["subject"] = inserted ? null : "Subject of " + orderId,
        ["state"] = "AwaitingRelease",
        ["currentRound"] = 1,
        ["createdUtc"] = "2026-01-15T08:00:00Z",
        ["viaTool"] = "assistant",
        ["pendingQuestion"] = null,
        ["insertedValues"] = inserted,
        ["latestDraft"] = new JsonObject
        {
            ["draftId"] = "draft-of-" + orderId,
            ["round"] = 1,
            ["state"] = "AwaitingRelease",
            ["templateKey"] = "letter",
            ["format"] = "Docx",
            ["createdUtc"] = "2026-01-15T08:01:00Z",
            ["insertedValues"] = inserted,
        },
    };
}
