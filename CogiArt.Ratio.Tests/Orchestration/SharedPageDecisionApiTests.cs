// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using CogiArt.Common.Api.Auth;
using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Presentation.Hosting;
using Microsoft.Net.Http.Headers;
using Shouldly;

namespace CogiArt.Ratio.Tests.Orchestration;

/// <summary>
/// A page that shows several apps (<c>Ratio:Hosting:FrameOrigins</c>) starts and cancels requests; deciding on a waiting call
/// is done on Ratio's own page: the answer names it and the card keeps waiting.
/// </summary>
[TestFixture]
[NonParallelizable]
public class SharedPageDecisionApiTests
{
    private const string Approve = "Approve";
    private const string Decline = "Decline";
    private const string FrameOrigin = "https://apps.example.org";
    private const int UndefinedDecision = 7;

    [TestCase(Approve)]
    [TestCase(Decline)]
    [TestCase(UndefinedDecision)]
    public async Task Deciding_is_done_on_the_own_page_and_the_card_keeps_waiting(object decision)
    {
        await using var bed = await StartAsync();
        var ownOrigin = OwnOrigin(bed);
        From(bed, FrameOrigin);
        var (runId, pendingId) = await WaitingRunAsync(bed);

        foreach (var origin in new[] { FrameOrigin, null })
        {
            From(bed, origin);
            using var request = new HttpRequestMessage(HttpMethod.Post, $"{OrchestrationTestBed.RunsPath}/{runId}/confirmations/{pendingId}")
            {
                Content = JsonContent.Create(new { decision }),
            };
            request.Headers.Add("Sec-Fetch-Site", "same-origin");
            var response = await bed.Client.SendAsync(request);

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
