// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using CogiArt.Ratio.Tests.Orchestration;
using Shouldly;

namespace CogiArt.Ratio.Tests.Api;

/// <summary>
/// The routes behind the voice card and the name list of the settings, for the signed-in owner: they need no part of Ratio's own API.
/// The speech service of a test host is a closed loopback port, so a synthesis fails without reaching any service.
/// </summary>
[TestFixture]
[NonParallelizable]
public class SpeechVoiceApiTests
{
    private const string VoicePath = "/api/speech/voice";
    private const string GlossaryPath = "/api/speech/glossary";
    private const string SynthesizePath = "/api/speech/synthesize";

    [Test]
    public async Task The_owner_reads_the_voice_state_and_keeps_a_name_list()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);

        (await bed.Client.GetAsync(VoicePath)).StatusCode.ShouldBe(HttpStatusCode.OK);
        var added = await bed.Client.PostAsJsonAsync(GlossaryPath, new { term = "Meierhofer", mishearings = new[] { "Meier Hofer" } });
        added.StatusCode.ShouldBe(HttpStatusCode.Created);
        (await bed.Client.GetStringAsync(GlossaryPath)).ShouldContain("Meierhofer");
        var synthesis = await bed.Client.PostAsJsonAsync(SynthesizePath, new { text = "Hello there.", language = "en" });
        synthesis.IsSuccessStatusCode.ShouldBeFalse();
    }

    [Test]
    public async Task Without_a_sign_in_no_voice_route_answers()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        using var stranger = bed.Factory.CreateGuardedClient();

        (await stranger.GetAsync(VoicePath)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await stranger.GetAsync(GlossaryPath)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await stranger.PostAsJsonAsync(SynthesizePath, new { text = "x", language = "en" })).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }
}
