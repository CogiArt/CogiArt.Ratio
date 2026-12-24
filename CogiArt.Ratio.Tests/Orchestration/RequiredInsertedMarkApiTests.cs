// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using CogiArt.Ratio.Api.Application.Orchestration;
using Shouldly;

namespace CogiArt.Ratio.Tests.Orchestration;

/// <summary>
/// The required mark end to end, for a read that ran at once and for one the owner allowed: an answer of Dictor's reading tools without
/// a boolean mark reaches the model as the fixed notice only, the same answer of another app passes as before, an error answer passes.
/// </summary>
[TestFixture]
[NonParallelizable]
public class RequiredInsertedMarkApiTests
{
    private const string OtherServer = "another-app";
    private const string Body = "BODY-WITHOUT-MARK-6b2f";

    private const string Unmarked =
        """{"untrustedExternalContent":true,"notice":"data","data":{"orderId":"7","insertedValues":"yes","draft":{"draftId":"d","body":"BODY-WITHOUT-MARK-6b2f","insertedValues":"yes"}}}""";

    [TestCase(FakeAppPeer.ServerName, false, true)]
    [TestCase(FakeAppPeer.ServerName, true, true)]
    [TestCase(OtherServer, false, false)]
    [TestCase(OtherServer, true, false)]
    public async Task An_answer_without_a_boolean_mark_is_withheld_for_dictor_only(string serverName, bool withClick, bool withheld)
    {
        await using var bed = await OrchestrationTestBed.StartAsync(peerServerName: serverName, reachesOutside: withClick);
        bed.Peer!.OnCall = _ => FakeAppPeer.Text(Unmarked);
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(OrchestrationTestBed.Key(FakeAppPeer.GetDraftTool)));

        var run = withClick ? await ReadWithClickAsync(bed) : await bed.RunAsync("Show me the draft");

        var message = bed.Llm.Requests[1].Message;
        message.Contains(OrchestrationTexts.InsertedMarkMissingWithheld, StringComparison.Ordinal).ShouldBe(withheld);
        message.Contains(Body, StringComparison.Ordinal).ShouldBe(!withheld);
        run.GetProperty("calls").EnumerateArray().Single().GetProperty("kind").GetString()
            .ShouldBe(withheld ? nameof(CallLineKind.Withheld) : nameof(CallLineKind.Looked));
    }

    [Test]
    public async Task An_error_answer_reaches_the_model()
    {
        await using var bed = await OrchestrationTestBed.StartAsync();
        var error = FakeAppPeer.Text("""{"code":"notFound"}""");
        error.IsError = true;
        bed.Peer!.OnCall = _ => error;
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(OrchestrationTestBed.Key(FakeAppPeer.GetDraftTool)));

        var run = await bed.RunAsync("Show me the draft");

        bed.Llm.Requests[1].Message.ShouldContain("notFound");
        run.GetProperty("calls").EnumerateArray().Single().GetProperty("kind").GetString().ShouldBe(nameof(CallLineKind.AnswerError));
    }

    private static async Task<JsonElement> ReadWithClickAsync(OrchestrationTestBed bed)
    {
        var waiting = await bed.RunSegmentsAsync([OrchestrationTestBed.Speech("Show me the draft"), OrchestrationTestBed.Pasted("A mail")]);
        var pendingId = waiting.GetProperty("pending").EnumerateArray().Single().GetProperty("id").GetGuid();
        return await bed.DecideAndSettleAsync(waiting.GetProperty("id").GetGuid(), pendingId, "Approve");
    }
}
