// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Text.Json;
using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Tests.Integration;
using Shouldly;

namespace CogiArt.Ratio.Tests.Orchestration;

/// <summary>
/// The owner's readiness (<c>GET api/readiness</c>): what is missing before the first request, without starting a run or asking a model.
/// </summary>
[TestFixture]
[NonParallelizable]
public class ReadinessApiTests
{
    private const string ReadinessPath = "/api/readiness";

    [Test]
    public async Task A_fresh_owner_is_told_which_apps_are_missing_without_a_run()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);

        var response = await bed.Client.GetAsync(ReadinessPath);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Headers.CacheControl!.NoStore.ShouldBeTrue();
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        body.RootElement.GetProperty("notices").EnumerateArray()
            .Select(notice => (notice.GetProperty("kind").GetString(), notice.GetProperty("app").GetString()))
            .ShouldBe(
            [
                (nameof(ConnectionNoticeKind.NotConnected), "Dictor"),
                (nameof(ConnectionNoticeKind.NotConnected), "Auditus"),
                (nameof(ConnectionNoticeKind.NotConnected), "Visus"),
            ]);
        (await bed.Client.GetAsync("/api/runs/current")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task A_missing_model_is_named()
    {
        await using var bed = await OrchestrationTestBed.StartAsync();
        bed.Llm.HasModel = false;

        using var body = JsonDocument.Parse(await bed.Client.GetStringAsync(ReadinessPath));

        body.RootElement.GetProperty("notices").EnumerateArray().Select(notice => notice.GetProperty("kind").GetString())
            .ShouldContain(nameof(ConnectionNoticeKind.NoModel));
        bed.Llm.Requests.ShouldBeEmpty();
    }
}
