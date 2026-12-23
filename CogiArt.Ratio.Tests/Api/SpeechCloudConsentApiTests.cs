// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CogiArt.Common.Api.Speech.Cloud;
using CogiArt.Common.Api.Speech.Settings;
using CogiArt.Ratio.Api.Infrastructure.Persistence;
using CogiArt.Ratio.Tests.Orchestration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Shouldly;

namespace CogiArt.Ratio.Tests.Api;

/// <summary>
/// The owner's permission for a cloud speech service in Ratio: a recording leaves this PC only after the owner agreed to the provider
/// and its host, also for a choice stored before the library asked for it, and without a local speech service nothing is taken by
/// itself. The cloud provider of the test host is a fake whose address is never called.
/// </summary>
[TestFixture]
[NonParallelizable]
public class SpeechCloudConsentApiTests
{
    private const string SettingsPath = "/api/speech/settings";
    private const string StatusPath = "/api/speech/status";
    private const string ConsentPath = "/api/speech/settings/cloud-consent";
    private const string LocalSttUrlKey = "Speech:LocalSttUrl";
    private const string LocalEngine = "LocalStt";

    private static readonly CloudSpeechModel Cloud = CloudSpeechModels.All[0];

    [Test]
    public async Task An_own_cloud_choice_stored_before_is_off_until_the_owner_agrees_and_again_after_taking_it_back()
    {
        await using var bed = await StartAsync();
        await StoreCloudChoiceAsync(bed);

        await ShouldWaitForConsentAsync(bed);
        var question = (await ReadAsync(bed, SettingsPath)).GetProperty("cloudQuestions")[0];
        question.GetProperty("host").GetString().ShouldBe(UncalledCloudSpeechProviders.Host);
        (await bed.Client.PostAsJsonAsync(ConsentPath, question)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await ReadAsync(bed, StatusPath)).GetProperty("ready").GetBoolean().ShouldBeTrue();

        using var withdraw = new HttpRequestMessage(HttpMethod.Delete, ConsentPath) { Content = JsonContent.Create(question) };
        (await bed.Client.SendAsync(withdraw)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await ShouldWaitForConsentAsync(bed);
    }

    [Test]
    public async Task Choosing_a_cloud_model_needs_the_host_that_was_shown()
    {
        await using var bed = await StartAsync();

        var without = await bed.Client.PutAsJsonAsync(SettingsPath, new { engine = LocalEngine, recognitionModel = Cloud.Id });
        var with = await bed.Client.PutAsJsonAsync(
            SettingsPath, new { engine = LocalEngine, recognitionModel = Cloud.Id, recognitionHost = UncalledCloudSpeechProviders.Host });

        without.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        with.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await ReadAsync(bed, StatusPath)).GetProperty("ready").GetBoolean().ShouldBeTrue();
    }

    [Test]
    public async Task Without_a_local_service_no_cloud_service_is_taken_by_itself()
    {
        await using var bed = await StartAsync(new Dictionary<string, string?> { [LocalSttUrlKey] = string.Empty });

        var status = await ReadAsync(bed, StatusPath);

        status.GetProperty("ready").GetBoolean().ShouldBeFalse();
        status.GetProperty("reason").GetString().ShouldBe("NoLocalService");
        (await ReadAsync(bed, SettingsPath)).GetProperty("engine").GetString().ShouldBe("None");
    }

    [Test]
    public async Task Without_a_sign_in_no_consent_route_answers()
    {
        await using var bed = await StartAsync();
        using var stranger = bed.Factory.CreateGuardedClient();
        var question = new { kind = "recognition", service = Cloud.ProviderName, host = UncalledCloudSpeechProviders.Host };
        using var withdraw = new HttpRequestMessage(HttpMethod.Delete, ConsentPath) { Content = JsonContent.Create(question) };

        (await stranger.PostAsJsonAsync(ConsentPath, question)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await stranger.SendAsync(withdraw)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    private static Task<OrchestrationTestBed> StartAsync(IReadOnlyDictionary<string, string?>? settings = null) =>
        OrchestrationTestBed.StartAsync(
            settings,
            connectPeer: false,
            services: services =>
            {
                services.RemoveAll<ICloudSpeechProviderSource>();
                services.AddSingleton<ICloudSpeechProviderSource>(new UncalledCloudSpeechProviders(Cloud.ProviderId));
            });

    private static async Task StoreCloudChoiceAsync(OrchestrationTestBed bed)
    {
        using var scope = bed.Factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<RatioDbContext>();
        context.Add(new SpeechSetting
        {
            Id = SpeechFieldLimits.SingleRowId,
            Engine = SpeechEngine.LocalStt,
            RecognitionModel = Cloud.Id,
            UpdatedUtc = DateTime.UtcNow,
        });
        await context.SaveChangesAsync();
    }

    private static async Task<JsonElement> ReadAsync(OrchestrationTestBed bed, string path) =>
        await bed.Client.GetFromJsonAsync<JsonElement>(path);

    private static async Task ShouldWaitForConsentAsync(OrchestrationTestBed bed)
    {
        var status = await ReadAsync(bed, StatusPath);
        status.GetProperty("ready").GetBoolean().ShouldBeFalse();
        status.GetProperty("cloudConsentNeeded").GetBoolean().ShouldBeTrue();
    }
}
