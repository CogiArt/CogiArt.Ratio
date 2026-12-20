// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.Core;
using Klacks.Common.Api.Llm;
using Klacks.Common.Api.McpClient;
using Klacks.Common.Api.Speech.PostProcess;
using Klacks.Common.Api.Speech.Stt;
using Klacks.Regista.Api.Application.Orchestration;
using Klacks.Regista.Api.Infrastructure.Persistence;
using Klacks.Regista.Api.Infrastructure.Security;
using Klacks.Regista.Tests.Integration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Shouldly;

namespace Klacks.Regista.Tests.Api;

/// <summary>
/// Pins which areas of Klacks.Common Regista runs: the McpClient area is on (Regista calls the tools of other apps) with its own token
/// purpose and no https host (only apps on this PC over loopback), the Auth and LLM areas are on, and the MCP server and Devices are
/// off: none of their options is on and the model has none of their tables. The Speech area is on for the microphone of the shared bar
/// (local Klacks.Stt client, merged post-processing, the speech tables); the test host points the Stt address to a closed loopback port,
/// so a test host can never reach the owner's running Klacks.Stt.
/// </summary>
[TestFixture]
public class AreaSwitchTests
{
    private const string CommonNamespace = "Klacks.Common.Api.";
    private static readonly string[] OffAreaNamespaces = ["Mcp", "Devices"];
    private static readonly string[] OnSpeechNamespaces = ["Speech"];

    private RegistaApiFactory? _factory;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _factory = new RegistaApiFactory();
    }

    [TearDown]
    public void TearDown() => _factory?.Dispose();

    [Test]
    public void The_mcp_client_area_is_on_with_its_own_purpose_and_loopback_only()
    {
        var options = _factory!.Services.GetRequiredService<IOptions<KlacksCommonOptions>>().Value;
        using var scope = _factory.Services.CreateScope();

        options.McpClient.Enabled.ShouldBeTrue();
        options.McpClient.SecretPurpose.ShouldBe(DataProtectionSetup.McpClientSecretPurpose);
        options.McpClient.AllowedHttpsHosts.ShouldBeEmpty();
        options.McpClient.MaxToolCallsPerRun.ShouldBe(RegistaOrchestrationOptions.LibraryCallsPerRun);
        (RegistaOrchestrationOptions.MaxToolCallsLimit + RegistaOrchestrationOptions.MaxJobWaitCallsLimit)
            .ShouldBeLessThanOrEqualTo(KcMcpClientOptions.MaxMaxToolCallsPerRun);
        scope.ServiceProvider.GetService<IKcMcpClientService>().ShouldNotBeNull();
    }

    [Test]
    public void Auth_and_llm_are_on_and_the_three_secret_purposes_differ()
    {
        var options = _factory!.Services.GetRequiredService<IOptions<KlacksCommonOptions>>().Value;

        options.Auth.Enabled.ShouldBeTrue();
        options.Llm.Enabled.ShouldBeTrue();
        new[] { options.Llm.SecretPurpose, options.Auth.SecretPurpose, options.McpClient.SecretPurpose }.Distinct().Count().ShouldBe(3);
    }

    [Test]
    public void Mcp_server_and_devices_are_off_and_register_nothing()
    {
        var options = _factory!.Services.GetRequiredService<IOptions<KlacksCommonOptions>>().Value;
        using var scope = _factory.Services.CreateScope();

        options.Mcp.Enabled.ShouldBeFalse();
        options.Devices.Enabled.ShouldBeFalse();
        scope.ServiceProvider.GetRequiredService<RegistaDbContext>().Model.GetEntityTypes()
            .Select(entity => entity.ClrType.Namespace ?? string.Empty)
            .Where(IsInArea(OffAreaNamespaces))
            .ShouldBeEmpty();
    }

    [Test]
    public void Speech_is_on_with_the_local_stt_client()
    {
        var options = _factory!.Services.GetRequiredService<IOptions<KlacksCommonOptions>>().Value;
        using var scope = _factory.Services.CreateScope();

        options.Speech.Enabled.ShouldBeTrue();
        options.Speech.PostProcessing.ShouldBe(SpeechPostProcessingMode.Merged);
        options.Speech.LocalSttAvailable.ShouldBeTrue();
        options.Speech.LocalSttUrl.ShouldBe(RegistaApiFactory.UnusedLocalSttUrl);
        _factory.Services.GetService<LocalSttClient>().ShouldNotBeNull();
        scope.ServiceProvider.GetRequiredService<RegistaDbContext>().Model.GetEntityTypes()
            .Select(entity => entity.ClrType.Namespace ?? string.Empty)
            .Where(IsInArea(OnSpeechNamespaces))
            .ShouldNotBeEmpty();
        options.Llm.Tasks.ShouldContain(task => task.Key == LlmTaskKeys.SpeechPostProcess && !task.FallbackToDefault);
    }

    private static Func<string, bool> IsInArea(string[] areas) =>
        ns => areas.Any(area => ns == CommonNamespace + area || ns.StartsWith(CommonNamespace + area + ".", StringComparison.Ordinal));
}
