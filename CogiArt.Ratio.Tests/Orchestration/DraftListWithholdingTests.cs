// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using CogiArt.Common.Api.Mcp.Tools;
using CogiArt.Common.Api.McpClient.Run;
using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Domain.Constants;
using ModelContextProtocol.Protocol;
using Shouldly;

namespace CogiArt.Ratio.Tests.Orchestration;

/// <summary>
/// Hard rule 3 on Dictor's order list: a marked entry alone is withheld and keeps only its order id, its creation time and Ratio's mark;
/// the result says first how many are withheld. Every shape but exactly the expected one withholds the whole list, as does every other
/// tool and every other app. The entry shape is read from the writing app's source, not captured from a running app.
/// </summary>
[TestFixture]
public class DraftListWithholdingTests
{
    private const string Function = "app__list_drafts";
    private const string UntrustedNotice = "untrusted";
    private const int MaxChars = 64_000;

    [Test]
    public void One_marked_entry_between_two_others_is_withheld_alone()
    {
        var forModel = ForModel(Frame(DraftListSample.OneMarkedBetweenTwo()));

        forModel[ToolResultForModel.OutcomeKey]!.GetValue<string>().ShouldBe(nameof(McpClientCallOutcome.Ok));
        var entries = Entries(forModel);
        entries.Count.ShouldBe(3);
        entries[0].ToJsonString().ShouldBe(DraftListSample.Plain(DraftListSample.FirstOrder).ToJsonString());
        entries[2].ToJsonString().ShouldBe(DraftListSample.Plain(DraftListSample.LastOrder).ToJsonString());
        ShouldBeWithheld(entries[1], DraftListSample.MarkedOrder, DraftListSample.MarkedCreatedAnew);
        ShouldHoldNothingMarked(forModel);
    }

    [Test]
    public void The_result_says_before_the_list_how_many_entries_are_missing()
    {
        var forModel = ForModel(Frame(DraftListSample.OneMarkedBetweenTwo()));

        var keys = forModel.Select(pair => pair.Key).ToList();
        keys.ShouldBe([ToolResultForModel.ToolKey, ToolResultForModel.OutcomeKey, ToolResultForModel.TextKey, ToolResultForModel.ResultKey]);
        forModel[ToolResultForModel.TextKey]!.GetValue<string>().ShouldBe(Notice(1));
        Notice(1).ShouldStartWith("This list is incomplete.");
        Notice(1).ShouldContain(": 1.");
    }

    [Test]
    public void A_list_of_marked_entries_only_keeps_every_entry_as_withheld()
    {
        var forModel = ForModel(Frame(DraftListSample.Answer(
            DraftListSample.Marked(DraftListSample.FirstOrder), DraftListSample.Marked(DraftListSample.MarkedOrder))));

        forModel[ToolResultForModel.TextKey]!.GetValue<string>().ShouldBe(Notice(2));
        var entries = Entries(forModel);
        entries.Count.ShouldBe(2);
        ShouldBeWithheld(entries[0], DraftListSample.FirstOrder, DraftListSample.MarkedCreatedAnew);
        ShouldBeWithheld(entries[1], DraftListSample.MarkedOrder, DraftListSample.MarkedCreatedAnew);
        ShouldHoldNothingMarked(forModel);
    }

    [Test]
    public void A_list_without_a_mark_reaches_the_model_unchanged()
    {
        var frame = Frame(DraftListSample.Answer(DraftListSample.Plain(DraftListSample.FirstOrder), DraftListSample.Plain(DraftListSample.LastOrder)));

        var forModel = ForModel(frame);

        forModel[ToolResultForModel.ResultKey]!.ToJsonString().ShouldBe(frame.ToJsonString());
        forModel.ContainsKey(ToolResultForModel.TextKey).ShouldBeFalse();
    }

    [Test]
    public void A_list_without_its_marked_entries_still_counts_as_foreign_text()
    {
        var split = ForModel(Frame(DraftListSample.OneMarkedBetweenTwo()));
        var whole = ForModel(Frame(DraftListSample.OneMarkedBetweenTwo()[..^2]));
        var clear = ForModel(Frame(DraftListSample.Answer(DraftListSample.Plain(DraftListSample.FirstOrder))));

        ForeignSources.Of(split).ShouldNotBeNull().Connection.ShouldBe(OrchestrationTestBed.ConnectionName);
        ForeignSources.Of(whole).ShouldBeNull();
        ToolResultForModel.IsPartlyWithheld(split).ShouldBeTrue();
        ToolResultForModel.IsPartlyWithheld(whole).ShouldBeFalse();
        ToolResultForModel.IsPartlyWithheld(clear).ShouldBeFalse();
    }

    [Test]
    public void The_source_frame_is_not_changed()
    {
        var frame = Frame(DraftListSample.OneMarkedBetweenTwo());
        var before = frame.ToJsonString();

        ForModel(frame);

        frame.ToJsonString().ShouldBe(before);
    }

    [Test]
    public void A_creation_time_that_is_no_date_is_left_out()
    {
        var marked = DraftListSample.Marked(DraftListSample.MarkedOrder);
        marked["createdUtc"] = DraftListSample.Secret;

        var forModel = ForModel(Frame(DraftListSample.Answer(marked)));

        ShouldBeWithheld(Entries(forModel).Single(), DraftListSample.MarkedOrder, null);
        ShouldHoldNothingMarked(forModel);
    }

    [Test]
    public void An_entry_whose_latest_draft_alone_is_marked_is_withheld()
    {
        var marked = DraftListSample.Plain(DraftListSample.MarkedOrder);
        marked["subject"] = DraftListSample.Secret;
        marked["latestDraft"]!["insertedValues"] = true;

        var forModel = ForModel(Frame(DraftListSample.Answer(marked, DraftListSample.Plain(DraftListSample.LastOrder))));

        forModel[ToolResultForModel.TextKey]!.GetValue<string>().ShouldBe(Notice(1));
        ShouldHoldNothingMarked(forModel);
    }

    [Test]
    public void An_order_without_a_draft_stays_beside_a_withheld_one()
    {
        var empty = DraftListSample.Plain(DraftListSample.LastOrder);
        empty["latestDraft"] = null;

        var forModel = ForModel(Frame(DraftListSample.Answer(DraftListSample.Marked(DraftListSample.MarkedOrder), empty)));

        forModel[ToolResultForModel.TextKey]!.GetValue<string>().ShouldBe(Notice(1));
        Entries(forModel)[1].ToJsonString().ShouldBe(empty.ToJsonString());
    }

    [Test]
    public void An_order_that_occurs_twice_withholds_everything()
    {
        ShouldWithholdEverything(ForModel(Frame(DraftListSample.Answer(
            DraftListSample.Plain(DraftListSample.MarkedOrder), DraftListSample.Marked(DraftListSample.MarkedOrder)))));
    }

    [TestCase("LatestDraft", """{"insertedValues":"yes"}""")]
    [TestCase("drafts", """[{"insertedValues":1}]""")]
    [TestCase("InsertedValues", "false")]
    [TestCase("note", "\"text\"")]
    [TestCase("state", """{"insertedValues":1}""")]
    [TestCase("subject", """["text"]""")]
    [TestCase("latestDraft", """{"insertedValues":false}""")]
    [TestCase("latestDraft", "\"text\"")]
    public void An_unknown_key_or_a_nested_value_in_an_entry_withholds_everything(string key, string value)
    {
        foreach (var inMarked in new[] { false, true })
        {
            var plain = DraftListSample.Plain(DraftListSample.FirstOrder);
            var marked = DraftListSample.Marked(DraftListSample.MarkedOrder);
            (inMarked ? marked : plain)[key] = JsonNode.Parse(value);

            ShouldWithholdEverything(ForModel(Frame(DraftListSample.Answer(plain, marked))));
        }
    }

    [TestCase("InsertedValues", "false")]
    [TestCase("note", "\"text\"")]
    [TestCase("state", """{"insertedValues":1}""")]
    [TestCase("insertedValues", "\"yes\"")]
    [TestCase("insertedValues", "null")]
    public void An_unknown_key_or_an_odd_value_in_a_latest_draft_withholds_everything(string key, string value)
    {
        var odd = DraftListSample.Plain(DraftListSample.FirstOrder);
        odd["latestDraft"]![key] = JsonNode.Parse(value);

        ShouldWithholdEverything(ForModel(Frame(DraftListSample.Answer(odd, DraftListSample.Marked(DraftListSample.MarkedOrder)))));
    }

    [TestCase("subject")]
    [TestCase("viaTool")]
    [TestCase("latestDraft")]
    public void A_missing_key_in_an_entry_withholds_everything(string key)
    {
        var odd = DraftListSample.Plain(DraftListSample.FirstOrder);
        odd.Remove(key).ShouldBeTrue();

        ShouldWithholdEverything(ForModel(Frame(DraftListSample.Answer(odd, DraftListSample.Marked(DraftListSample.MarkedOrder)))));
    }

    [Test]
    public void A_doubled_key_only_in_the_latest_draft_of_an_unmarked_entry_withholds_everything()
    {
        const string Once = "\"draftId\":\"draft-of-" + DraftListSample.FirstOrder + "\"";
        var text = DraftListSample.OneMarkedBetweenTwo();
        text.Split(Once).Length.ShouldBe(2);

        ShouldWithholdEverything(ForModel(Frame(text.Replace(Once, Once + "," + Once, StringComparison.Ordinal))));
    }

    [Test]
    public void A_mark_in_a_json_string_inside_an_entry_withholds_that_entry()
    {
        var hidden = DraftListSample.Plain(DraftListSample.MarkedOrder);
        hidden["subject"] = "{\"insertedValues\":true,\"name\":\"" + DraftListSample.Secret + "\"}";

        var forModel = ForModel(Frame(DraftListSample.Answer(hidden, DraftListSample.Plain(DraftListSample.LastOrder))));

        forModel[ToolResultForModel.TextKey]!.GetValue<string>().ShouldBe(Notice(1));
        Entries(forModel)[1]["subject"]!.GetValue<string>().ShouldBe(DraftListSample.Subject(DraftListSample.LastOrder));
        ShouldHoldNothingMarked(forModel);
    }

    [Test]
    public void A_broken_answer_is_withheld_as_a_whole()
    {
        ShouldWithholdEverything(ForModel(Frame(DraftListSample.OneMarkedBetweenTwo()[..^2])));
    }

    [Test]
    public void An_answer_the_app_cut_is_withheld_as_a_whole()
    {
        ShouldWithholdEverything(ForModel(Frame(DraftListSample.OneMarkedBetweenTwo()[..^20] + McpToolTexts.Truncated)));
    }

    [Test]
    public void An_answer_the_library_cut_is_withheld_as_a_whole()
    {
        var text = DraftListSample.OneMarkedBetweenTwo();
        var frame = Frame(text, maxChars: text.Length - 1);
        frame[McpClientResultFrame.TruncatedKey]!.GetValue<bool>().ShouldBeTrue();

        ShouldWithholdEverything(ForModel(frame));
    }

    [Test]
    public void A_complete_text_in_a_frame_flagged_as_cut_is_withheld_as_a_whole()
    {
        var frame = Frame(DraftListSample.OneMarkedBetweenTwo());
        frame[McpClientResultFrame.TruncatedKey] = true;

        ShouldWithholdEverything(ForModel(frame));
    }

    [Test]
    public void An_unknown_field_outside_the_entries_withholds_everything()
    {
        var answer = JsonNode.Parse(DraftListSample.OneMarkedBetweenTwo())!.AsObject();
        answer["summary"] = DraftListSample.Secret;
        ShouldWithholdEverything(ForModel(Frame(answer.ToJsonString())));

        var frame = Frame(DraftListSample.OneMarkedBetweenTwo());
        frame["summary"] = DraftListSample.Secret;
        ShouldWithholdEverything(ForModel(frame));

        var sourced = Frame(DraftListSample.OneMarkedBetweenTwo());
        sourced[McpClientResultFrame.SourceKey]!["summary"] = DraftListSample.Secret;
        ShouldWithholdEverything(ForModel(sourced));
    }

    [Test]
    public void A_mark_in_a_json_string_outside_the_entries_withholds_everything()
    {
        var answer = JsonNode.Parse(DraftListSample.OneMarkedBetweenTwo())!.AsObject();
        answer[McpUntrustedFrame.NoticeKey] = "{\"insertedValues\":true}";

        ShouldWithholdEverything(ForModel(Frame(answer.ToJsonString())));
    }

    [Test]
    public void Another_notice_of_the_app_is_not_passed_on()
    {
        var answer = JsonNode.Parse(DraftListSample.OneMarkedBetweenTwo())!.AsObject();
        answer[McpUntrustedFrame.NoticeKey] = DraftListSample.Secret;

        var forModel = ForModel(Frame(answer.ToJsonString()));

        forModel[ToolResultForModel.TextKey]!.GetValue<string>().ShouldBe(Notice(1));
        Entries(forModel).Count.ShouldBe(3);
        ShouldHoldNothingMarked(forModel);
    }

    [TestCase("\"insertedValues\":true", "\"insertedValues\":true,\"insertedValues\":false")]
    [TestCase("\"orderId\":", "\"subject\":\"x\",\"orderId\":")]
    [TestCase("\"untrustedExternalContent\":true", "\"untrustedExternalContent\":true,\"untrustedExternalContent\":true")]
    public void A_doubled_key_withholds_everything(string once, string doubled)
    {
        var text = DraftListSample.OneMarkedBetweenTwo();
        text.ShouldContain(once);

        ShouldWithholdEverything(ForModel(Frame(text.Replace(once, doubled, StringComparison.Ordinal))));
    }

    [TestCase("orderId", "\"order-marked\"")]
    [TestCase("orderId", "\"0B6F1C52-5D0F-4C1C-9B57-2F3F0F6F1A03\"")]
    [TestCase("orderId", "7")]
    [TestCase("insertedValues", "\"false\"")]
    [TestCase("insertedValues", "null")]
    public void An_entry_without_a_canonical_id_or_a_boolean_mark_withholds_everything(string key, string value)
    {
        var odd = DraftListSample.Plain(DraftListSample.LastOrder);
        odd[key] = JsonNode.Parse(value);

        ShouldWithholdEverything(ForModel(Frame(DraftListSample.Answer(DraftListSample.Marked(DraftListSample.MarkedOrder), odd))));
    }

    [Test]
    public void An_entry_that_is_no_object_withholds_everything()
    {
        ShouldWithholdEverything(ForModel(Frame(DraftListSample.Answer(DraftListSample.Marked(DraftListSample.MarkedOrder), DraftListSample.Secret))));
        ShouldWithholdEverything(ForModel(Frame(DraftListSample.Answer(DraftListSample.Marked(DraftListSample.MarkedOrder), null))));
    }

    [Test]
    public void Anything_beside_the_one_text_withholds_everything()
    {
        var text = new TextContentBlock { Text = DraftListSample.OneMarkedBetweenTwo() };
        ShouldWithholdEverything(ForModel(Build(new CallToolResult { Content = [text, new TextContentBlock { Text = "more" }] })));
        ShouldWithholdEverything(ForModel(Build(new CallToolResult
        {
            Content = [text],
            StructuredContent = JsonDocument.Parse("{\"a\":1}").RootElement.Clone(),
        })));

        var omitted = Build(new CallToolResult { Content = [text] });
        omitted[McpUntrustedFrame.DataKey]!.AsArray().Add(new JsonObject { [McpClientResultFrame.OmittedKey] = "image" });
        ShouldWithholdEverything(ForModel(omitted));
    }

    [Test]
    public void An_error_answer_is_withheld_as_a_whole()
    {
        var frame = Build(new CallToolResult { IsError = true, Content = [new TextContentBlock { Text = DraftListSample.OneMarkedBetweenTwo() }] });

        ShouldWithholdEverything(ForModel(frame, McpClientCallOutcome.ToolError));
        ShouldWithholdEverything(ForModel(frame));
    }

    [Test]
    public void The_same_answer_of_another_tool_or_another_app_is_withheld_as_a_whole()
    {
        ShouldWithholdEverything(ForModel(Frame(DraftListSample.OneMarkedBetweenTwo(), tool: FakeAppPeer.GetDraftTool)));
        ShouldWithholdEverything(ToolResultForModel.Of(Function, Result(Frame(DraftListSample.OneMarkedBetweenTwo()), McpClientCallOutcome.Ok)));
    }

    private static void ShouldBeWithheld(JsonNode entry, string orderId, string? created)
    {
        var expected = new JsonObject
        {
            ["orderId"] = orderId,
            [DraftListSplit.WithheldKey] = true,
            ["notice"] = OrchestrationTexts.ListEntryWithheld,
        };
        if (created is not null)
        {
            expected["createdUtc"] = created;
        }

        entry.ToJsonString().ShouldBe(expected.ToJsonString());
    }

    private static void ShouldHoldNothingMarked(JsonObject forModel)
    {
        var message = ToolResultForModel.Message([forModel]);
        message.ShouldNotContain(DraftListSample.Secret);
        message.ShouldNotContain(DraftListSample.MarkedState);
        message.ShouldNotContain(DraftListSample.MarkedDraft);
        message.ShouldNotContain(DraftListSample.MarkedDraftTime);
        message.ShouldNotContain(DraftListSample.MarkedRound.ToString(CultureInfo.InvariantCulture));
    }

    private static void ShouldWithholdEverything(JsonObject forModel)
    {
        forModel[ToolResultForModel.OutcomeKey]!.GetValue<string>().ShouldBe(ToolResultForModel.WithheldOutcome);
        forModel[ToolResultForModel.TextKey]!.GetValue<string>()
            .ShouldBeOneOf(OrchestrationTexts.InsertedValuesWithheld, OrchestrationTexts.DraftUncheckableWithheld);
        forModel.Count.ShouldBe(3);
    }

    private static string Notice(int withheld) => string.Format(CultureInfo.InvariantCulture, OrchestrationTexts.ListEntriesWithheld, withheld);

    private static List<JsonNode> Entries(JsonObject forModel)
    {
        var text = forModel[ToolResultForModel.ResultKey]![McpUntrustedFrame.DataKey]!.AsArray().Single()!.GetValue<string>();
        return JsonNode.Parse(text)![McpUntrustedFrame.DataKey]!.AsArray().Select(entry => entry!).ToList();
    }

    private static JsonObject ForModel(JsonObject frame, McpClientCallOutcome outcome = McpClientCallOutcome.Ok) =>
        ToolResultForModel.Of(Function, Result(frame, outcome), ofDictor: true);

    private static McpClientCallResult Result(JsonObject frame, McpClientCallOutcome outcome) => new(outcome, frame, null, string.Empty);

    private static JsonObject Frame(string text, string tool = DictorListProtocol.ListDrafts, int maxChars = MaxChars) =>
        Build(new CallToolResult { Content = [new TextContentBlock { Text = text }] }, tool, maxChars);

    private static JsonObject Build(CallToolResult result, string tool = DictorListProtocol.ListDrafts, int maxChars = MaxChars) =>
        McpClientResultFrame.Build(result, OrchestrationTestBed.ConnectionName, tool, UntrustedNotice, maxChars);
}
