// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Nodes;
using Klacks.Common.Api.McpClient.Run;
using ModelContextProtocol.Protocol;
using Klacks.Regista.Api.Application.Orchestration;
using Shouldly;

namespace Klacks.Regista.Tests.Orchestration;

/// <summary>
/// Hard rule 3 in isolation: the guard finds <c>insertedValues: true</c> wherever the library's frame carries it (structured content,
/// a JSON text, a JSON text inside another app's frame, escaped, as the string "true"), fails closed for a draft cut before its mark, and
/// lets clear results through.
/// </summary>
[TestFixture]
public class InsertedValuesGuardTests
{
    [TestCase("{\"draft\":{\"draftId\":\"d\",\"insertedValues\":true}}")]
    [TestCase("{\"untrustedExternalContent\":true,\"data\":{\"draft\":{\"draftId\":\"d\",\"InsertedValues\":\"true\"}}}")]
    [TestCase("{\"outer\":\"{\\\"draftId\\\":\\\"d\\\",\\\"insertedValues\\\":true}\"}")]
    public void A_text_block_with_inserted_values_is_found(string text)
    {
        InsertedValuesGuard.Check(Frame(text, truncated: false)).ShouldBe(DraftValueCheck.InsertedValues);
    }

    [Test]
    public void Structured_content_with_inserted_values_is_found()
    {
        var frame = Frame("draft", truncated: false);
        ((JsonArray)frame["data"]!).Add(new JsonObject { ["structuredContent"] = JsonNode.Parse("{\"draft\":{\"draftId\":\"d\",\"insertedValues\":true}}") });

        InsertedValuesGuard.Check(frame).ShouldBe(DraftValueCheck.InsertedValues);
    }

    [Test]
    public void A_cut_text_that_still_shows_the_mark_is_found()
    {
        InsertedValuesGuard.Check(Frame("{\"draftId\":\"d\",\"insertedValues\": true, \"body\":\"Dear Hans", truncated: true))
            .ShouldBe(DraftValueCheck.InsertedValues);
    }

    [Test]
    public void A_draft_cut_before_its_mark_is_uncheckable()
    {
        InsertedValuesGuard.Check(Frame("{\"draft\":{\"draftId\":\"d\",\"body\":\"Dear Hans", truncated: true))
            .ShouldBe(DraftValueCheck.Uncheckable);
    }

    [TestCase("{\"draft\":{\"draftId\":\"d\",\"insertedValues\":false}}")]
    [TestCase("plain mail text about values")]
    [TestCase("{\"messages\":[{\"text\":\"insertedValues are great\"}]}")]
    public void A_clear_result_passes(string text)
    {
        InsertedValuesGuard.Check(Frame(text, truncated: false)).ShouldBe(DraftValueCheck.Clear);
    }

    [Test]
    public void A_cut_result_without_a_draft_passes()
    {
        InsertedValuesGuard.Check(Frame("[{\"from\":\"a\",\"text\":\"long mail", truncated: true)).ShouldBe(DraftValueCheck.Clear);
    }

    [Test]
    public void A_long_pennino_draft_cut_by_the_library_frame_is_uncheckable()
    {
        var draft = PenninoFrame(new string('a', 40_000), inserted: false);

        var frame = McpClientResultFrame.Build(Text(draft), "Pennino", "get_draft", "untrusted", LibraryDefaultMaxResultChars);

        InsertedValuesGuard.Check(frame).ShouldBe(DraftValueCheck.Uncheckable);
    }

    [Test]
    public void A_pennino_order_whose_messages_push_the_draft_past_the_cut_is_uncheckable()
    {
        var messages = new JsonArray(Enumerable.Range(0, 10)
            .Select(_ => (JsonNode)new JsonObject { ["round"] = 1, ["author"] = "Owner", ["text"] = new string('\u00fc', 2_000) })
            .ToArray());
        var order = new JsonObject
        {
            ["untrustedExternalContent"] = true,
            ["notice"] = "data",
            ["data"] = new JsonObject
            {
                ["orderId"] = "o1",
                ["messages"] = messages,
                ["draft"] = new JsonObject { ["draftId"] = "d1", ["body"] = "Dear Hans", ["insertedValues"] = true },
            },
        }.ToJsonString();
        var frame = McpClientResultFrame.Build(Text(order), "Pennino", "get_draft", "untrusted", LibraryDefaultMaxResultChars);
        ((JsonArray)frame["data"]!)[0]!.GetValue<string>().ShouldNotContain("draftId");

        InsertedValuesGuard.Check(frame).ShouldBe(DraftValueCheck.Uncheckable);
    }

    [TestCase(true, DraftValueCheck.InsertedValues)]
    [TestCase(false, DraftValueCheck.Clear)]
    public void A_short_pennino_draft_in_the_library_frame_is_judged_by_its_mark(bool inserted, DraftValueCheck expected)
    {
        var frame = McpClientResultFrame.Build(Text(PenninoFrame("Dear NAME-0001", inserted)), "Pennino", "get_draft", "untrusted", LibraryDefaultMaxResultChars);

        InsertedValuesGuard.Check(frame).ShouldBe(expected);
    }

    [Test]
    public void A_text_with_a_duplicate_key_does_not_break_the_guard()
    {
        Should.NotThrow(() => InsertedValuesGuard.Check(Frame("{\"a\":1,\"a\":2}", truncated: false)));
        InsertedValuesGuard.Check(Frame("{\"draftId\":\"d\",\"insertedValues\":true,\"insertedValues\":true}", truncated: false))
            .ShouldBe(DraftValueCheck.InsertedValues);
    }

    private const int LibraryDefaultMaxResultChars = 32_000;

    private static CallToolResult Text(string text) => new() { Content = [new TextContentBlock { Text = text }] };

    private static string PenninoFrame(string body, bool inserted)
    {
        var draft = new JsonObject
        {
            ["draftId"] = "d1",
            ["round"] = 1,
            ["fields"] = new JsonObject { ["recipient"] = "NAME-0001" },
            ["body"] = body,
            ["truncated"] = false,
            ["openPlaceholders"] = 1,
            ["insertedValues"] = inserted,
        };
        return new JsonObject
        {
            ["untrustedExternalContent"] = true,
            ["notice"] = "data",
            ["data"] = new JsonObject { ["orderId"] = "o1", ["draft"] = draft },
        }.ToJsonString();
    }

    private static JsonObject Frame(string text, bool truncated) => new()
    {
        ["untrustedExternalContent"] = true,
        ["notice"] = "untrusted",
        ["source"] = new JsonObject { ["connection"] = "Pennino", ["tool"] = "get_draft" },
        ["isError"] = false,
        ["truncated"] = truncated,
        ["data"] = new JsonArray(text),
    };
}
