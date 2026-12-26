// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Mime;
using System.Text;
using CogiArt.Common.Api.Auth;
using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Presentation.Hosting;
using Microsoft.Net.Http.Headers;
using Shouldly;

namespace CogiArt.Ratio.Tests.Orchestration;

/// <summary>
/// A page that shows several apps (<c>Ratio:Hosting:FrameOrigins</c>) starts and cancels requests and declines a waiting
/// call; allowing one, and every body that is not a clear decline, is done on Ratio's own page: the answer names it and the card keeps waiting.
/// </summary>
[TestFixture]
[NonParallelizable]
public class SharedPageDecisionApiTests
{
    private const string Approve = "Approve";
    private const string Decline = "Decline";
    private const string FrameOrigin = "https://apps.example.org";
    private const string UnknownOrigin = "https://other.example.org";

    [TestCase("""{"decision":"Approve"}""")]
    [TestCase("""{"decision":0}""")]
    [TestCase("""{"decision":7}""")]
    [TestCase("""{"decision":null}""")]
    [TestCase("""{"decision":"Later"}""")]
    [TestCase("""{"decision":["Decline"]}""")]
    [TestCase("""{"decision":"Approve","decision":"Decline"}""")]
    [TestCase("""{"decision":"Decline","decision":"Approve"}""")]
    [TestCase("""{"decision":"Decline","Decision":"Approve"}""")]
    [TestCase("""{"Decision":"Approve","decision":"Decline"}""")]
    [TestCase("""{"decision":"Decline"}{"decision":"Approve"}""")]
    [TestCase("""{"decision":"Decline" """)]
    [TestCase("""{"other":"Decline"}""")]
    [TestCase("""[]""")]
    [TestCase("""null""")]
    [TestCase("")]
    public async Task Anything_but_a_clear_decline_is_done_on_the_own_page_and_the_card_keeps_waiting(string body)
    {
        await using var bed = await StartAsync();
        var ownOrigin = OwnOrigin(bed);
        From(bed, FrameOrigin);
        var (runId, pendingId) = await WaitingRunAsync(bed);

        foreach (var origin in new[] { FrameOrigin, null })
        {
            From(bed, origin);
            var response = await DecideAsync(bed, runId, pendingId, body);

            response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
            response.Headers.GetValues(KcFreshSignIn.HeaderName).ShouldBe([KcFreshSignIn.OwnPageValue]);
        }

        (await bed.ReadAsync(runId)).GetProperty("status").GetString().ShouldBe(nameof(OrchestrationRunStatus.AwaitingConfirmation));
        bed.Peer!.CallsOf(FakeAppPeer.CreateDraftTool).ShouldBe(0);

        From(bed, ownOrigin);
        await bed.DecideAndSettleAsync(runId, pendingId, Approve);
        bed.Peer.CallsOf(FakeAppPeer.CreateDraftTool).ShouldBe(1);
    }

    [Test]
    public async Task Declining_works_from_the_shared_page_and_the_call_never_runs()
    {
        await using var bed = await StartAsync();
        From(bed, FrameOrigin);
        var (runId, pendingId) = await WaitingRunAsync(bed);
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text("Not done."));

        var run = await bed.DecideAndSettleAsync(runId, pendingId, Decline);

        run.GetProperty("status").GetString().ShouldBe(nameof(OrchestrationRunStatus.Answered));
        bed.Peer!.CallsOf(FakeAppPeer.CreateDraftTool).ShouldBe(0);
        From(bed, OwnOrigin(bed));
        (await bed.DecideAsync(runId, pendingId, Approve)).IsSuccessStatusCode.ShouldBeFalse();
        bed.Peer.CallsOf(FakeAppPeer.CreateDraftTool).ShouldBe(0);
    }

    [Test]
    public async Task Declining_from_an_unknown_page_is_refused_and_the_card_keeps_waiting()
    {
        await using var bed = await StartAsync();
        From(bed, FrameOrigin);
        var (runId, pendingId) = await WaitingRunAsync(bed);

        From(bed, UnknownOrigin);
        (await bed.DecideAsync(runId, pendingId, Decline)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        From(bed, FrameOrigin);
        (await bed.ReadAsync(runId)).GetProperty("status").GetString().ShouldBe(nameof(OrchestrationRunStatus.AwaitingConfirmation));
    }

    [Test]
    public async Task Cancelling_works_from_the_shared_page()
    {
        await using var bed = await StartAsync();
        From(bed, FrameOrigin);
        var (runId, _) = await WaitingRunAsync(bed);

        (await bed.CancelAsync(runId)).StatusCode.ShouldBe(HttpStatusCode.OK);

        (await bed.ReadAsync(runId)).GetProperty("status").GetString().ShouldBe(nameof(OrchestrationRunStatus.Stopped));
        bed.Peer!.CalledTools.ShouldBeEmpty();
    }

    private static Task<OrchestrationTestBed> StartAsync() => OrchestrationTestBed.StartAsync(
        new Dictionary<string, string?> { [RatioHostingSettings.FrameOriginsKey + ":0"] = FrameOrigin });

    private static async Task<HttpResponseMessage> DecideAsync(OrchestrationTestBed bed, Guid runId, Guid pendingId, string body)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{OrchestrationTestBed.RunsPath}/{runId}/confirmations/{pendingId}")
        {
            Content = new StringContent(body, Encoding.UTF8, MediaTypeNames.Application.Json),
        };
        request.Headers.Add("Sec-Fetch-Site", "same-origin");
        return await bed.Client.SendAsync(request);
    }

    private static string OwnOrigin(OrchestrationTestBed bed) => bed.Client.BaseAddress!.GetLeftPart(UriPartial.Authority);

    private static void From(OrchestrationTestBed bed, string? origin)
    {
        bed.Client.DefaultRequestHeaders.Remove(HeaderNames.Origin);
        if (origin is not null)
        {
            bed.Client.DefaultRequestHeaders.Add(HeaderNames.Origin, origin);
        }
    }

    private static async Task<(Guid RunId, Guid PendingId)> WaitingRunAsync(OrchestrationTestBed bed)
    {
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(OrchestrationTestBed.Key(FakeAppPeer.CreateDraftTool), new { text = "x" }));
        var run = await bed.RunAsync("Draft");
        return (run.GetProperty("id").GetGuid(), run.GetProperty("pending").EnumerateArray().Single().GetProperty("id").GetGuid());
    }
}
