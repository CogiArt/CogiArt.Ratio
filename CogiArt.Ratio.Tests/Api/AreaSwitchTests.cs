// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink;
using CogiArt.Common.Api.AppLink.SignIn.Linked;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Llm;
using CogiArt.Common.Api.McpClient;
using CogiArt.Common.Api.Profile;
using CogiArt.Common.Api.Speech.PostProcess;
using CogiArt.Common.Api.Speech.Stt;
using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Infrastructure.Common;
using CogiArt.Ratio.Api.Infrastructure.Persistence;
using CogiArt.Ratio.Api.Infrastructure.Security;
using CogiArt.Ratio.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Shouldly;

namespace CogiArt.Ratio.Tests.Api;

/// <summary>
/// Pins which areas of CogiArt.Common Ratio runs: the McpClient area is on (Ratio calls the tools of other apps) with its own token
/// purpose and no https host (only apps on this PC over loopback), the Auth and LLM areas are on, and the MCP server and Devices are
/// off: none of their options is on and the model has none of their tables; the profile area is off too. The linked side of the shared sign-in is registered with its tables and does nothing until root pairs Ratio with the house. Of AppLink only the linked side is on (Ratio takes its AI
/// providers from Auditus), with its own secret purpose and only the source table. The Speech area is on for the microphone of the shared bar
/// (local Klacks.Stt client, merged post-processing, the speech tables); the test host points the Stt address to a closed loopback port,
/// so a test host can never reach the owner's running Klacks.Stt.
/// </summary>
[TestFixture]
public class AreaSwitchTests
{
    private const string CommonNamespace = "CogiArt.Common.Api.";
    private static readonly string[] OffAreaNamespaces = ["Mcp", "Devices"];
    private static readonly string[] OnSpeechNamespaces = ["Speech"];

    private RatioApiFactory? _factory;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _factory = new RatioApiFactory();
    }

    [TearDown]
    public void TearDown() => _factory?.Dispose();

    [Test]
    public void The_mcp_client_area_is_on_with_its_own_purpose_and_loopback_only()
    {
        var options = _factory!.Services.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value;
        using var scope = _factory.Services.CreateScope();

        options.McpClient.Enabled.ShouldBeTrue();
        options.McpClient.SecretPurpose.ShouldBe(DataProtectionSetup.McpClientSecretPurpose);
        options.McpClient.AllowedHttpsHosts.ShouldBeEmpty();
        options.McpClient.MaxToolCallsPerRun.ShouldBe(RatioOrchestrationOptions.LibraryCallsPerRun);
        (RatioOrchestrationOptions.MaxToolCallsLimit + RatioOrchestrationOptions.MaxJobWaitCallsLimit)
            .ShouldBeLessThanOrEqualTo(KcMcpClientOptions.MaxMaxToolCallsPerRun);
        scope.ServiceProvider.GetService<IKcMcpClientService>().ShouldNotBeNull();
    }

    [Test]
    public void Auth_and_llm_are_on_and_the_three_secret_purposes_differ()
    {
        var options = _factory!.Services.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value;

        options.Auth.Enabled.ShouldBeTrue();
        options.Llm.Enabled.ShouldBeTrue();
        new[] { options.Llm.SecretPurpose, options.Auth.SecretPurpose, options.McpClient.SecretPurpose }.Distinct().Count().ShouldBe(3);
    }

    [Test]
    public void Mcp_server_and_devices_are_off_and_register_nothing()
    {
        var options = _factory!.Services.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value;
        using var scope = _factory.Services.CreateScope();

        options.Mcp.Enabled.ShouldBeFalse();
        options.Devices.Enabled.ShouldBeFalse();
        scope.ServiceProvider.GetRequiredService<RatioDbContext>().Model.GetEntityTypes()
            .Select(entity => entity.ClrType.Namespace ?? string.Empty)
            .Where(IsInArea(OffAreaNamespaces))
            .ShouldBeEmpty();
    }

    [Test]
    public void Only_the_linked_side_of_app_link_is_on_with_its_own_purpose()
    {
        var options = _factory!.Services.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value;
        using var scope = _factory.Services.CreateScope();

        options.AppLink.LinkedEnabled.ShouldBeTrue();
        options.AppLink.SourceEnabled.ShouldBeFalse();
        options.AppLink.AppName.ShouldBe(RatioCommonSettings.AppName);
        options.AppLink.SecretPurpose.ShouldBe(DataProtectionSetup.AppLinkSecretPurpose);
        new[] { options.Llm.SecretPurpose, options.Auth.SecretPurpose, options.McpClient.SecretPurpose, options.AppLink.SecretPurpose }
            .Distinct().Count().ShouldBe(4);
        var tables = scope.ServiceProvider.GetRequiredService<RatioDbContext>().Model.GetEntityTypes()
            .Select(entity => entity.GetTableName())
            .ToList();
        tables.ShouldContain(AppLinkTables.Source);
        tables.ShouldContain(AppLinkTables.SharedSection);
        tables.ShouldNotContain(AppLinkTables.Client);
    }

    [Test]
    public void The_profile_area_is_off_and_has_no_table()
    {
        var options = _factory!.Services.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value;
        using var scope = _factory.Services.CreateScope();

        options.Profile.Enabled.ShouldBeFalse();
        scope.ServiceProvider.GetRequiredService<RatioDbContext>().Model.GetEntityTypes()
            .Select(entity => entity.GetTableName())
            .ShouldNotContain(ProfileTables.Profile);
    }

    [Test]
    public void The_linked_side_of_the_shared_sign_in_is_registered_next_to_the_own_password()
    {
        var options = _factory!.Services.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value;
        using var scope = _factory.Services.CreateScope();

        options.Auth.Enabled.ShouldBeTrue();
        scope.ServiceProvider.GetService<SignInSourceClient>().ShouldNotBeNull();
        scope.ServiceProvider.GetRequiredService<RatioDbContext>().Model.GetEntityTypes()
            .Select(entity => entity.ClrType.Namespace ?? string.Empty)
            .Where(ns => ns.StartsWith(CommonNamespace + "AppLink.SignIn", StringComparison.Ordinal))
            .Distinct()
            .ShouldBe([CommonNamespace + "AppLink.SignIn.Emergency", CommonNamespace + "AppLink.SignIn.Linked"], ignoreOrder: true);
    }

    [Test]
    public void Speech_is_on_with_the_local_stt_client()
    {
        var options = _factory!.Services.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value;
        using var scope = _factory.Services.CreateScope();

        options.Speech.Enabled.ShouldBeTrue();
        options.Speech.PostProcessing.ShouldBe(SpeechPostProcessingMode.Merged);
        options.Speech.LocalSttAvailable.ShouldBeTrue();
        options.Speech.LocalSttUrl.ShouldBe(RatioApiFactory.UnusedLocalSttUrl);
        _factory.Services.GetService<LocalSttClient>().ShouldNotBeNull();
        scope.ServiceProvider.GetRequiredService<RatioDbContext>().Model.GetEntityTypes()
            .Select(entity => entity.ClrType.Namespace ?? string.Empty)
            .Where(IsInArea(OnSpeechNamespaces))
            .ShouldNotBeEmpty();
        options.Llm.Tasks.ShouldContain(task => task.Key == LlmTaskKeys.SpeechPostProcess && !task.FallbackToDefault);
    }

    private static Func<string, bool> IsInArea(string[] areas) =>
        ns => areas.Any(area => ns == CommonNamespace + area || ns.StartsWith(CommonNamespace + area + ".", StringComparison.Ordinal));
}
