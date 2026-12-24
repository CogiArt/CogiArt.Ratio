// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Nodes;
using CogiArt.Common.Api.Mcp.Tools;
using CogiArt.Common.Api.McpClient.Run;
using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Domain.Constants;
using ModelContextProtocol.Protocol;
using Shouldly;

namespace CogiArt.Ratio.Tests.Orchestration;

/// <summary>
/// Hard rule 3 for Dictor's reading and job tools: a missing or non-boolean mark withholds the result, and every answer Dictor really gives
/// without inserted values still passes. The shapes are read from the writing app's source, not captured from a running app.
/// </summary>
[TestFixture]
public class RequiredInsertedMarkTests
{
    private const string Function = "app__tool";
    private const int MaxChars = 64_000;

    [Test]
    public void The_real_answers_of_a_list_pass()
    {
        var withoutDraft = DraftListSample.Plain(DraftListSample.LastOrder);
        withoutDraft["latestDraft"] = null;

        ShouldPass(List());
        ShouldPass(List(withoutDraft.DeepClone()));
        ShouldPass(List(DraftListSample.Plain(DraftListSample.FirstOrder), withoutDraft));
    }

    [Test]
    public void The_real_answers_of_a_single_order_pass()
    {
        var withoutDraft = Order();
        withoutDraft["draft"] = null;
        var withoutMessages = Order();
        withoutMessages["messages"] = new JsonArray();
        var sheet = Order();
        sheet["draft"]!["fields"] = JsonNode.Parse("""{"title":"T","sheets":[{"name":"S","columns":[{"header":"A"}],"rows":[[{"text":"x"},null]]}]}""");

        ShouldPass(Single(Order()));
        ShouldPass(Single(withoutDraft));
        ShouldPass(Single(withoutMessages));
        ShouldPass(Single(sheet));
    }

    [TestCase("""{"code":"notFound"}""")]
    [TestCase("""{"code":"invalidInput"}""")]
    [TestCase("""{"code":"scope_not_allowed"}""")]
    public void A_refusal_of_a_reading_tool_passes(string text)
    {
        foreach (var tool in DictorListProtocol.ReadTools)
        {
            var result = ForModel(Frame(tool, text, isError: true), McpClientCallOutcome.ToolError);

            result[ToolResultForModel.OutcomeKey]!.GetValue<string>().ShouldBe(nameof(McpClientCallOutcome.ToolError));
            result.ContainsKey(ToolResultForModel.ResultKey).ShouldBeTrue();
        }
    }

    [TestCase("""{"code":"x","insertedValues":"yes"}""")]
    [TestCase("""{"code":"x","draft":{"body":"text"}}""")]
    [TestCase("""{"code":"x","body":"Dear Hans"}""")]
    [TestCase("""{"code":"Dear Hans"}""")]
    [TestCase("""{"code":"aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa"}""")]
    [TestCase("""{"code":{"a":"b"}}""")]
    [TestCase("""{"code":""}""")]
    [TestCase("""{"code":"x","code":"y"}""")]
    [TestCase("""{"reason":"x"}""")]
    [TestCase("""["notFound"]""")]
    [TestCase("""{"code":"notFound"} [result truncated]""")]
    [TestCase("""{"subject":"Dear Hans","body":"cut he""")]
    [TestCase("broken {\"insertedValues\":\"yes\"")]
    [TestCase("Dear Hans")]
    [TestCase("")]
    public void Any_other_error_answer_of_a_reading_tool_is_withheld(string text)
    {
        foreach (var tool in DictorListProtocol.ReadTools)
        {
            ShouldBeWithheld(Frame(tool, text, isError: true), McpClientCallOutcome.ToolError);
        }
    }

    [Test]
    public void A_refusal_in_a_frame_flagged_as_cut_is_withheld()
    {
        var frame = Frame(DictorListProtocol.GetDraft, """{"code":"notFound"}""", isError: true);
        frame[McpClientResultFrame.TruncatedKey] = true;

        ShouldBeWithheld(frame, McpClientCallOutcome.ToolError);
    }

    [TestCase(null)]
    [TestCase("null")]
    [TestCase("\"yes\"")]
    [TestCase("1")]
    public void A_finished_draft_of_a_job_tool_without_a_boolean_mark_is_withheld_as_done(string? mark)
    {
        foreach (var tool in DictorJobProtocol.JobTools)
        {
            var result = ForModel(Frame(tool, Finished(WithMark(Order()["draft"]!.DeepClone().AsObject(), mark))), McpClientCallOutcome.Ok);

            result[ToolResultForModel.OutcomeKey]!.GetValue<string>().ShouldBe(ToolResultForModel.WithheldOutcome);
            result[ToolResultForModel.TextKey]!.GetValue<string>().ShouldBe(OrchestrationTexts.FinishedDraftWithheld);
            result.ContainsKey(ToolResultForModel.ResultKey).ShouldBeFalse();
        }
    }

    [TestCase("""{"status":"done","turn":{"draft":"Dear Hans"}}""")]
    [TestCase("""{"status":"done","turn":{"draft":["Dear Hans"]}}""")]
    [TestCase("""{"status":"done","turn":{"draft":null,"latestDraft":{"body":"Dear Hans"}}}""")]
    [TestCase("""{"status":"done","turn":{"draft":null},"draft":{"body":"Dear Hans"}}""")]
    [TestCase("""{"status":"done","turn":null,"others":[{"Draft":{"body":"Dear Hans","insertedValues":"no"}}]}""")]
    [TestCase("""{"status":"done","turn":{"orderId":"o","draft":{"draftId":"d","insertedValues":"yes","insertedValues":false}}}""")]
    public void A_draft_anywhere_in_a_done_job_answer_without_a_boolean_mark_is_withheld_as_done(string data)
    {
        ShouldWithholdJob(data, OrchestrationTexts.FinishedDraftWithheld);
    }

    [TestCase("""{"status":"done","status":"done","turn":{"draft":{"body":"Dear Hans"}}}""")]
    [TestCase("""{"turn":{"draft":{"body":"Dear Hans"}}}""")]
    [TestCase("""{"status":1,"turn":{"draft":{"body":"Dear Hans"}}}""")]
    [TestCase("""{"status":"finished","turn":{"orderId":"o","draft":{"draftId":"d","body":"cut he""")]
    public void A_withheld_job_answer_without_a_readable_done_is_not_told_as_done(string data)
    {
        ShouldWithholdJob(data, OrchestrationTexts.JobAnswerWithheld);
    }

    [TestCase("""{"status":"done","turn":{"orderId":"o","draft":{"draftId":"d","insertedValues":true}}}""", OrchestrationTexts.FinishedDraftWithValuesWithheld)]
    [TestCase("""{"turn":{"orderId":"o","draft":{"draftId":"d","insertedValues":true}}}""", OrchestrationTexts.JobAnswerWithheld)]
    [TestCase("""{"status":"done","status":"done","turn":{"draft":{"insertedValues":true}}}""", OrchestrationTexts.JobAnswerWithheld)]
    public void A_job_answer_with_inserted_values_is_told_as_done_only_when_that_is_readable(string data, string text)
    {
        ShouldWithholdJob(data, text);
    }

    [Test]
    public void The_other_answers_of_a_job_tool_pass()
    {
        foreach (var tool in DictorJobProtocol.JobTools)
        {
            ShouldPass(Frame(tool, Finished(Order()["draft"]!.DeepClone())));
            ShouldPass(Frame(tool, Finished(null, "To whom?")));
            ShouldPass(Frame(tool, Finished(null, """{"draft":{"body":"text"}}""")));
            ShouldPass(Frame(tool, DictorJobStatusTests.WorkingText("0b9a8c7d-6e5f-4a3b-9c2d-1e0f2a3b4c5d")));
            ShouldPass(Frame(tool, "plain text"));

            var refused = Frame(tool, """{"code":"foreignOrder","reason":"only orders this token created"}""", isError: true);
            ForModel(refused, McpClientCallOutcome.ToolError).ContainsKey(ToolResultForModel.ResultKey).ShouldBeTrue();
        }
    }

    [TestCase(null)]
    [TestCase("null")]
    [TestCase("\"yes\"")]
    [TestCase("\"false\"")]
    [TestCase("1")]
    public void A_list_entry_without_a_boolean_mark_is_withheld(string? mark)
    {
        ShouldBeWithheld(List(DraftListSample.Plain(DraftListSample.FirstOrder), WithMark(DraftListSample.Plain(DraftListSample.LastOrder), mark)));
    }

    [TestCase(null)]
    [TestCase("null")]
    [TestCase("\"yes\"")]
    [TestCase("1")]
    public void A_latest_draft_without_a_boolean_mark_is_withheld(string? mark)
    {
        var order = DraftListSample.Plain(DraftListSample.FirstOrder);
        WithMark(order["latestDraft"]!.AsObject(), mark);

        ShouldBeWithheld(List(order));
    }

    [TestCase(null)]
    [TestCase("null")]
    [TestCase("\"yes\"")]
    [TestCase("1")]
    public void A_single_order_or_its_draft_without_a_boolean_mark_is_withheld(string? mark)
    {
        var inDraft = Order();
        WithMark(inDraft["draft"]!.AsObject(), mark);

        ShouldBeWithheld(Single(WithMark(Order(), mark)));
        ShouldBeWithheld(Single(inDraft));
    }

    [Test]
    public void A_mark_in_another_letter_case_does_not_replace_the_mark()
    {
        var order = WithMark(Order(), null);
        order["InsertedValues"] = false;

        ShouldBeWithheld(Single(order));
    }

    [Test]
    public void An_odd_mark_beside_the_real_one_is_withheld()
    {
        var order = Order();
        order["INSERTEDVALUES"] = "yes";
        ShouldBeWithheld(Single(order));

        var message = Order();
        message["messages"]![0]!["insertedValues"] = 1;
        ShouldBeWithheld(Single(message));
    }

    [TestCase("LatestDraft", """{"body":"text"}""")]
    [TestCase("draft", "\"text\"")]
    [TestCase("others", """[{"draftId":"d","body":"text"}]""")]
    [TestCase("others", """[{"OrderId":"o","body":"text"}]""")]
    public void Another_draft_or_order_in_the_answer_needs_its_own_mark(string key, string value)
    {
        var order = Order();
        order[key] = JsonNode.Parse(value);

        ShouldBeWithheld(Single(order));
    }

    [Test]
    public void An_entry_without_ids_still_needs_its_mark()
    {
        ShouldBeWithheld(List(new JsonObject { ["subject"] = "text" }));
        ShouldBeWithheld(List("text"));
        ShouldBeWithheld(Single(new JsonObject { ["subject"] = "text" }));
    }

    [Test]
    public void An_answer_that_is_not_dictors_frame_is_withheld()
    {
        ShouldBeWithheld(Frame(DictorListProtocol.GetDraft, "plain text"));
        ShouldBeWithheld(Frame(DictorListProtocol.GetDraft, Order().ToJsonString()));
        ShouldBeWithheld(Frame(DictorListProtocol.GetDraft, McpUntrustedFrame.Wrap(null).ToJsonString()));
        ShouldBeWithheld(Frame(DictorListProtocol.GetDraft, DraftListSample.Answer()));
        ShouldBeWithheld(Frame(DictorListProtocol.ListDrafts, McpUntrustedFrame.Wrap(Order()).ToJsonString()));
        ShouldBeWithheld(Frame(DictorListProtocol.GetDraft, string.Empty));
    }

    [Test]
    public void A_text_beside_the_answer_is_withheld()
    {
        var frame = Single(Order());
        frame[McpUntrustedFrame.DataKey]!.AsArray().Add("more");

        ShouldBeWithheld(frame);
    }

    [Test]
    public void A_doubled_mark_is_withheld()
    {
        ShouldBeWithheld(Frame(DictorListProtocol.GetDraft, """{"data":{"insertedValues":"yes","insertedValues":false}}"""));
    }

    [Test]
    public void Other_tools_and_other_apps_need_no_mark()
    {
        var unmarked = Frame("list_items", "plain text");
        ShouldPass(unmarked);

        var result = new McpClientCallResult(McpClientCallOutcome.Ok, Frame(DictorListProtocol.GetDraft, "plain text"), null, string.Empty);
        ToolResultForModel.Of(Function, result).ContainsKey(ToolResultForModel.ResultKey).ShouldBeTrue();
    }

    [Test]
    public void A_list_with_a_marked_entry_and_an_entry_without_a_mark_is_not_split()
    {
        var frame = List(DraftListSample.Marked(DraftListSample.MarkedOrder), WithMark(DraftListSample.Plain(DraftListSample.LastOrder), "\"yes\""));

        var result = ForModel(frame, McpClientCallOutcome.Ok);

        result[ToolResultForModel.OutcomeKey]!.GetValue<string>().ShouldBe(ToolResultForModel.WithheldOutcome);
        result[ToolResultForModel.TextKey]!.GetValue<string>().ShouldBe(OrchestrationTexts.InsertedValuesWithheld);
    }

    private static void ShouldWithholdJob(string data, string text)
    {
        foreach (var tool in DictorJobProtocol.JobTools)
        {
            var result = ForModel(
                Frame(tool, "{\"untrustedExternalContent\":true,\"notice\":\"data\",\"data\":" + data + "}"), McpClientCallOutcome.Ok);

            result[ToolResultForModel.OutcomeKey]!.GetValue<string>().ShouldBe(ToolResultForModel.WithheldOutcome);
            result[ToolResultForModel.TextKey]!.GetValue<string>().ShouldBe(text);
            result.ContainsKey(ToolResultForModel.ResultKey).ShouldBeFalse();
        }
    }

    private static string Finished(JsonNode? draft, string? question = null) => McpUntrustedFrame.Wrap(new JsonObject
    {
        ["status"] = "done",
        ["turn"] = new JsonObject
        {
            ["orderId"] = DraftListSample.FirstOrder, ["state"] = "AwaitingRelease", ["round"] = 1, ["question"] = question, ["draft"] = draft,
        },
    }).ToJsonString();

    private static JsonObject WithMark(JsonObject value, string? mark)
    {
        value.Remove("insertedValues");
        if (mark is not null)
        {
            value["insertedValues"] = JsonNode.Parse(mark);
        }

        return value;
    }

    private static JsonObject Order() => new()
    {
        ["orderId"] = DraftListSample.FirstOrder,
        ["subject"] = "Subject",
        ["insertedValues"] = false,
        ["state"] = "AwaitingRelease",
        ["verbatim"] = false,
        ["currentRound"] = 1,
        ["messagesOmitted"] = 0,
        ["messages"] = new JsonArray(
            new JsonObject
            {
                ["round"] = 1, ["author"] = "Owner", ["text"] = "Write a letter", ["truncated"] = false, ["viaTool"] = null,
                ["attachmentNames"] = new JsonArray("a.pdf"),
            },
            new JsonObject { ["round"] = 1, ["author"] = "Dictor", ["text"] = "Here it is", ["truncated"] = false, ["viaTool"] = null }),
        ["draft"] = new JsonObject
        {
            ["draftId"] = "0b6f1c52-5d0f-4c1c-9b57-2f3f0f6f1b01",
            ["round"] = 1,
            ["state"] = "AwaitingRelease",
            ["templateKey"] = "letter",
            ["format"] = "Docx",
            ["subject"] = "Subject",
            ["createdUtc"] = "2026-01-15T08:01:00Z",
            ["fields"] = new JsonObject { ["recipient"] = "NAME-0001" },
            ["body"] = "Dear NAME-0001",
            ["truncated"] = false,
            ["openPlaceholders"] = 1,
            ["insertedValues"] = false,
        },
    };

    private static void ShouldPass(JsonObject frame)
    {
        var result = ForModel(frame, McpClientCallOutcome.Ok);

        result[ToolResultForModel.OutcomeKey]!.GetValue<string>().ShouldBe(nameof(McpClientCallOutcome.Ok));
        result[ToolResultForModel.ResultKey]!.ToJsonString().ShouldBe(frame.ToJsonString());
    }

    private static void ShouldBeWithheld(JsonObject frame, McpClientCallOutcome outcome = McpClientCallOutcome.Ok)
    {
        var result = ForModel(frame, outcome);

        result[ToolResultForModel.OutcomeKey]!.GetValue<string>().ShouldBe(ToolResultForModel.WithheldOutcome);
        result[ToolResultForModel.TextKey]!.GetValue<string>().ShouldBe(OrchestrationTexts.InsertedMarkMissingWithheld);
        result.ContainsKey(ToolResultForModel.ResultKey).ShouldBeFalse();
    }

    private static JsonObject ForModel(JsonObject frame, McpClientCallOutcome outcome) =>
        ToolResultForModel.Of(Function, new McpClientCallResult(outcome, frame, null, string.Empty), ofDictor: true);

    private static JsonObject List(params JsonNode?[] entries) => Frame(DictorListProtocol.ListDrafts, DraftListSample.Answer(entries));

    private static JsonObject Single(JsonObject order) => Frame(DictorListProtocol.GetDraft, McpUntrustedFrame.Wrap(order).ToJsonString());

    private static JsonObject Frame(string tool, string text, bool isError = false) =>
        McpClientResultFrame.Build(
            new CallToolResult { IsError = isError, Content = [new TextContentBlock { Text = text }] },
            OrchestrationTestBed.ConnectionName, tool, "untrusted", MaxChars);
}
