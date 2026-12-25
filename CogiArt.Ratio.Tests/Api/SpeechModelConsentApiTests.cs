// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CogiArt.Common.Api.Speech.Install;
using CogiArt.Common.Api.Speech.Settings;
using CogiArt.Common.Api.Speech.Status;
using CogiArt.Common.Api.Speech.Stt;
using CogiArt.Common.Api.Speech.Transcription;
using CogiArt.Ratio.Tests.Orchestration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Shouldly;

namespace CogiArt.Ratio.Tests.Api;

/// <summary>
/// No speech model is installed without the owner's yes: a speech service with no model is only listed, the status
/// names what is missing, and only the model the owner asks for is installed. The speech service is replaced.
/// </summary>
[TestFixture]
[NonParallelizable]
public class SpeechModelConsentApiTests
{
    private const string StatusPath = "/api/speech/status";
    private const string InstallPath = "/api/speech/models/install";

    [Test]
    public async Task A_service_with_no_model_gets_only_what_the_owner_asks_for()
    {
        var service = new EmptySpeechService { Models = [] };
        await using var bed = await OrchestrationTestBed.StartAsync(
            connectPeer: false,
            services: services =>
            {
                services.RemoveAll<ILocalSttClient>();
                services.RemoveAll<ILocalSpeechModelsClient>();
                services.AddSingleton<ILocalSttClient>(service);
                services.AddSingleton<ILocalSpeechModelsClient>(service);
            });

        var missing = (await bed.Client.GetFromJsonAsync<JsonElement>(StatusPath)).GetProperty("missingModels");


        missing.EnumerateArray().Select(model => model.GetProperty("id").GetString())
            .ShouldBe([SpeechModelIds.Recognition, SpeechModelIds.Voice]);
        service.Installs.ShouldBeEmpty();

        var asked = await bed.Client.PostAsJsonAsync(InstallPath, new { modelIds = new[] { SpeechModelIds.Voice } });

        asked.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        for (var attempt = 0; attempt < 100 && service.Installs.Count == 0; attempt++)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(100));
        }

        await Task.Delay(TimeSpan.FromSeconds(1));
        service.Installs.ShouldBe([SpeechModelIds.Voice]);
    }

    /// <summary>Healthy; lists <see cref="Models"/> (null answers no list) and notes each installation asked for.</summary>
    private sealed class EmptySpeechService : ILocalSttClient, ILocalSpeechModelsClient
    {
        internal HashSet<string>? Models { get; set; }

        internal List<string> Installs { get; } = [];

        public Task<SpeechFailureKind?> CheckHealthAsync(string serviceUrl, CancellationToken cancellationToken) =>
            Task.FromResult<SpeechFailureKind?>(null);

        public Task<SpeechTranscriptionResult> TranscribeAsync(
            string serviceUrl, byte[] wav, string language, string model, CancellationToken cancellationToken) =>
            Task.FromResult(SpeechTranscriptionResult.Failed(SpeechFailureKind.Unreachable));

        public Task<IReadOnlySet<string>?> ListInstalledAsync(string serviceUrl, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlySet<string>?>(Models is null ? null : new HashSet<string>(Models));

        public Task<SpeechModelInstallOutcome> InstallAsync(string serviceUrl, string modelId, CancellationToken cancellationToken)
        {
            Installs.Add(modelId);
            Models?.Add(modelId);
            return Task.FromResult(SpeechModelInstallOutcome.Installed);
        }
    }
}
