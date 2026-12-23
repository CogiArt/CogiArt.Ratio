// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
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
    private const string SettingsPath = "/api/speech/settings";
    private const string OtherVoice = "supertonic:M2";

    [Test]
    public async Task The_owner_reads_the_voice_state_and_keeps_a_name_list()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);

        (await bed.Client.GetAsync(VoicePath)).StatusCode.ShouldBe(HttpStatusCode.OK);
        var added = await bed.Client.PostAsJsonAsync(GlossaryPath, new { term = "Meierhofer", mishearings = new[] { "Meier Hofer" } });
        added.StatusCode.ShouldBe(HttpStatusCode.Created);
        (await bed.Client.GetStringAsync(GlossaryPath)).ShouldContain("Meierhofer");
        var synthesis = await bed.Client.PostAsJsonAsync(SynthesizePath, new { text = "Hello there.", language = "en" });
        synthesis.StatusCode.ShouldBeOneOf(HttpStatusCode.Conflict, HttpStatusCode.BadGateway);
        (await synthesis.Content.ReadAsStringAsync()).ShouldContain("Unreachable");
    }

    [Test]
    public async Task The_owner_changes_and_deletes_a_name_and_saves_the_voice()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        var added = await bed.Client.PostAsJsonAsync(GlossaryPath, new { term = "Meierhofer", mishearings = new[] { "Meier Hofer" } });
        var id = (await added.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        var changed = await bed.Client.PutAsJsonAsync($"{GlossaryPath}/{id}", new { term = "Meyerhofer", mishearings = Array.Empty<string>() });
        changed.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await bed.Client.DeleteAsync($"{GlossaryPath}/{id}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await bed.Client.GetStringAsync(GlossaryPath)).ShouldNotContain("Meyerhofer");

        var stored = await bed.Client.GetFromJsonAsync<JsonElement>(SettingsPath);
        var saved = await bed.Client.PutAsJsonAsync(
            SettingsPath, new { engine = stored.GetProperty("engine").GetString(), spokenReplies = false, replyVoice = OtherVoice });
        saved.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var voice = await bed.Client.GetFromJsonAsync<JsonElement>(VoicePath);
        voice.GetProperty("spokenReplies").GetBoolean().ShouldBeFalse();
        voice.GetProperty("replyVoice").GetString().ShouldBe(OtherVoice);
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
