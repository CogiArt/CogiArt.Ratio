// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Speech;
using CogiArt.Common.Api.Speech.PostProcess;

namespace CogiArt.Ratio.Api.Infrastructure.Llm.Speech;

/// <summary>
/// Ratio's configuration of the local speech service (section <c>Speech</c>): <c>LocalSttUrl</c> (Klacks.Stt), <c>ApiKey</c> (its
/// bearer key, never logged), <c>CleanupUrl</c> and <c>CleanupModel</c> (optional local cleanup), bound into the options of
/// CogiArt.Common. Without an address (key missing or empty) Ratio runs without a local speech service: only the cloud models of the
/// model setting are offered (none is taken until the owner chooses one), the local address is never asked and there is no voice
/// (<see cref="KcSpeechOptions.LocalSttAvailable"/> off; the unused address keeps the library default, so the start does not fail on
/// an empty value). With an address the local service counts as there. No rule about the host here: the library checks the address.
/// Dictated text is post-processed in one call (<see cref="SpeechPostProcessingMode.Merged"/>, as in Dictor): the model of the task
/// <c>speech-postprocess</c> smooths and corrects it; the local cleanup service is not asked. The mode is set after binding, so the
/// configuration cannot switch it.
/// </summary>
public static class RatioSpeechSettings
{
    public const string SectionName = "Speech";
    public const string LocalSttUrlKey = SectionName + ":" + nameof(KcSpeechOptions.LocalSttUrl);

    /// <param name="configuration">The app configuration</param>
    /// <param name="options">The speech options of CogiArt.Common</param>
    public static void Bind(IConfiguration configuration, KcSpeechOptions options)
    {
        configuration.GetSection(SectionName).Bind(options);
        options.PostProcessing = SpeechPostProcessingMode.Merged;
        options.LocalSttAvailable = !string.IsNullOrWhiteSpace(configuration[LocalSttUrlKey]);
        if (!options.LocalSttAvailable)
        {
            options.LocalSttUrl = KcSpeechOptions.DefaultLocalSttUrl;
        }
    }
}
