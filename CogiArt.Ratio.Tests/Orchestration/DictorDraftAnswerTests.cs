// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Nodes;
using CogiArt.Common.Api.McpClient.Run;
using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Domain.Constants;
using Shouldly;

namespace CogiArt.Ratio.Tests.Orchestration;

/// <summary>
/// The order of a draft comes only from <c>data.turn.orderId</c> of a finished, uncut, successful answer, as a canonical GUID; a turn
/// with a question and no draft counts as asked back, anything unclear as nothing.
/// </summary>
[TestFixture]
public class DictorDraftAnswerTests
{
    private const string OrderId = "6f1c2a8e-3b4d-4e5f-9a0b-1c2d3e4f5a6b";

    [Test]
    public void A_finished_draft_gives_the_order_of_its_turn()
    {
        DictorDraftAnswer.Read(Result(Done(Turn(OrderId)))).ShouldBe(new DictorDraftResult(DraftNoteKind.Ready, OrderId));
    }

    [Test]
    public void A_question_without_a_draft_is_asked_back()
    {
        DictorDraftAnswer.Read(Result(Done(Turn(OrderId, draft: "null", question: "\"Who?\""))))
            .ShouldBe(new DictorDraftResult(DraftNoteKind.AskedBack, OrderId));
    }

    [TestCase("6F1C2A8E-3B4D-4E5F-9A0B-1C2D3E4F5A6B")]
    [TestCase("6f1c2a8e3b4d4e5f9a0b1c2d3e4f5a6b")]
    [TestCase("{6f1c2a8e-3b4d-4e5f-9a0b-1c2d3e4f5a6b}")]
    [TestCase(" 6f1c2a8e-3b4d-4e5f-9a0b-1c2d3e4f5a6b")]
    [TestCase("6f1c2a8e-3b4d-4e5f-9a0b-1c2d3e4f5a6b\n")]
    [TestCase("../settings")]
    public void Only_the_canonical_form_counts(string orderId)
    {
        DictorDraftAnswer.Read(Result(Done(Turn(orderId)))).ShouldBeNull();
    }

    [TestCase("{\"status\":\"done\",\"orderId\":\"6f1c2a8e-3b4d-4e5f-9a0b-1c2d3e4f5a6b\"}")]
    [TestCase("{\"status\":\"done\",\"turn\":{\"draft\":{\"orderId\":\"6f1c2a8e-3b4d-4e5f-9a0b-1c2d3e4f5a6b\"}}}")]
    [TestCase("{\"status\":\"done\",\"turn\":{\"orderId\":5,\"draft\":{}}}")]
    [TestCase("{\"status\":\"working\",\"turn\":{\"orderId\":\"6f1c2a8e-3b4d-4e5f-9a0b-1c2d3e4f5a6b\",\"draft\":{}}}")]
    [TestCase("{\"turn\":{\"orderId\":\"6f1c2a8e-3b4d-4e5f-9a0b-1c2d3e4f5a6b\",\"draft\":{}}}")]
    [TestCase("{\"status\":\"failed\",\"turn\":{\"orderId\":\"6f1c2a8e-3b4d-4e5f-9a0b-1c2d3e4f5a6b\",\"draft\":{}}}")]
    [TestCase("{\"status\":\"completed\",\"turn\":{\"orderId\":\"6f1c2a8e-3b4d-4e5f-9a0b-1c2d3e4f5a6b\",\"draft\":{}}}")]
    [TestCase("{\"status\":\"Done\",\"turn\":{\"orderId\":\"6f1c2a8e-3b4d-4e5f-9a0b-1c2d3e4f5a6b\",\"draft\":{}}}")]
    [TestCase("{\"status\":\"\",\"turn\":{\"orderId\":\"6f1c2a8e-3b4d-4e5f-9a0b-1c2d3e4f5a6b\",\"draft\":{}}}")]
    [TestCase("{\"status\":null,\"turn\":{\"orderId\":\"6f1c2a8e-3b4d-4e5f-9a0b-1c2d3e4f5a6b\",\"draft\":{}}}")]
    [TestCase("{\"status\":1,\"turn\":{\"orderId\":\"6f1c2a8e-3b4d-4e5f-9a0b-1c2d3e4f5a6b\",\"draft\":{}}}")]
    [TestCase("{\"status\":\"done\",\"turn\":{\"orderId\":\"6f1c2a8e-3b4d-4e5f-9a0b-1c2d3e4f5a6b\",\"draft\":null}}")]
    [TestCase("{\"status\":\"done\",\"turn\":{\"orderId\":\"6f1c2a8e-3b4d-4e5f-9a0b-1c2d3e4f5a6b\",\"draft\":{},\"question\":\"Who?\"}}")]
    public void Any_other_shape_is_nothing(string data)
    {
        DictorDraftAnswer.Read(Result("{\"untrustedExternalContent\":true,\"data\":" + data + "}")).ShouldBeNull();
    }

    [Test]
    public void A_failed_or_erroneous_answer_is_nothing()
    {
        var text = Done(Turn(OrderId));

        DictorDraftAnswer.Read(Result(text, McpClientCallOutcome.ToolError)).ShouldBeNull();
        DictorDraftAnswer.Read(Result(text, McpClientCallOutcome.ToolError, truncated: true)).ShouldBeNull();
        DictorDraftAnswer.Read(Result(text, truncated: true, isError: true)).ShouldBeNull();
        DictorDraftAnswer.Read(Result(text, isError: true)).ShouldBeNull();
        DictorDraftAnswer.Read(Result(text[..^10])).ShouldBeNull();
        DictorDraftAnswer.Read(new McpClientCallResult(McpClientCallOutcome.Ok, null, null, "text")).ShouldBeNull();
    }

    [Test]
    public void A_cut_answer_gives_nothing_even_when_it_says_done()
    {
        var cut = DictorJobProtocol.FrameStart + "data\"" + DictorJobProtocol.FrameDataStart + DictorJobProtocol.DoneDataStart
            + ",\"turn\":{\"orderId\":\"" + OrderId;

        DictorDraftAnswer.Read(Result(cut, truncated: true)).ShouldBeNull();
        DictorDraftAnswer.Read(Result(cut)).ShouldBeNull();
        DictorDraftAnswer.Read(Result(Done(Turn(OrderId)), truncated: true)).ShouldBeNull();
    }

    [Test]
    public void A_key_twice_in_the_turn_is_nothing_and_does_not_throw()
    {
        var turn = "{\"orderId\":\"" + OrderId + "\",\"orderId\":\"" + OrderId + "\",\"question\":null,\"draft\":{}}";

        DictorDraftAnswer.Read(Result(Done(turn))).ShouldBeNull();
    }

    [TestCase("""{"untrustedExternalContent":true,"data":{"status":"done","status":"done"}}""")]
    [TestCase("""{"untrustedExternalContent":true,"data":{"status":"done"},"data":{"status":"done"}}""")]
    [TestCase("""{"untrustedExternalContent":true,"data":{"status":"\ud800"}}""")]
    [TestCase("""{"untrustedExternalContent":true,"data":{"status":"done","turn":{"orderId":"\ud800","draft":{}}}}""")]
    public void An_unreadable_frame_is_nothing_and_does_not_throw(string text)
    {
        DictorDraftAnswer.Read(Result(text)).ShouldBeNull();
    }

    private static string Turn(string orderId, string draft = "{}", string question = "null") =>
        "{\"orderId\":" + System.Text.Json.JsonSerializer.Serialize(orderId) + ",\"question\":" + question + ",\"draft\":" + draft + "}";

    private static string Done(string turn) => "{\"untrustedExternalContent\":true,\"data\":{\"status\":\"done\",\"turn\":" + turn + "}}";

    private static McpClientCallResult Result(
        string text, McpClientCallOutcome outcome = McpClientCallOutcome.Ok, bool truncated = false, bool isError = false) =>
        new(
            outcome,
            new JsonObject
            {
                ["untrustedExternalContent"] = true, ["isError"] = isError, ["truncated"] = truncated, ["data"] = new JsonArray(text),
            },
            null, "text");
}
