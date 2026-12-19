// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Text;
using Shouldly;

namespace Klacks.Regista.Tests.Orchestration;

/// <summary>
/// A null or non-object element in the request's segments makes the body invalid (400), never a server error, and no model is called.
/// </summary>
[TestFixture]
[NonParallelizable]
public class NullSegmentApiTests
{
    [TestCase("{\"segments\":[null]}")]
    [TestCase("{\"segments\":[null,{\"kind\":\"Speech\",\"text\":\"a\"}]}")]
    [TestCase("{\"segments\":[5]}")]
    [TestCase("{\"segments\":[\"text\"]}")]
    public async Task A_bad_segment_element_is_refused_with_400(string body)
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);

        var response = await bed.Client.PostAsync(OrchestrationTestBed.RunsPath, new StringContent(body, Encoding.UTF8, "application/json"));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        bed.Llm.Requests.ShouldBeEmpty();
    }
}
