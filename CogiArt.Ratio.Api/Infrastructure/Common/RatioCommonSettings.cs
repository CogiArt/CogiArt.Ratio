// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.McpClient;
using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Api.Infrastructure.Llm;
using CogiArt.Ratio.Api.Infrastructure.Llm.Speech;
using CogiArt.Ratio.Api.Infrastructure.Security;

namespace CogiArt.Ratio.Api.Infrastructure.Common;

/// <summary>
/// Ratio's choices for CogiArt.Common, applied inside the <c>AddCogiArtCommon</c> callback: the UI languages de/en/fr/it; how the app
/// is reached is set beside this by <c>RatioHostingSettings</c>;
/// the LLM area on with its own keys and the tasks of <see cref="RatioLlmTasks"/>; the owner sign-in of the Auth area on (the McpClient
/// area requires it); the McpClient area on with its own token purpose, no https host allowed here (on a PC
/// plain http to loopback reaches the apps of this PC; on a server <c>RatioHostingSettings</c> allows https to the hosts the
/// administrator named, and the library refuses plain http there) and a call budget per run that holds Ratio's tool calls and its job waits together
/// (<see cref="RatioOrchestrationOptions.LibraryCallsPerRun"/>), framed results up to <see cref="MaxToolResultChars"/>, and the three apps a setup may connect:
/// Dictor (<see cref="DictorConnection"/>; it counts as passing things on, because Dictor sends texts to its language model), Auditus
/// (<see cref="AuditusConnection"/>; its tools only read, so it counts as passing nothing on) and Visus
/// (<see cref="VisusConnection"/>; it counts as passing things on, because Visus searches the internet); the Speech area on for the microphone of the shared bar (its address and
/// key come from <see cref="RatioSpeechSettings"/>); the linked side of AppLink on (Ratio pulls its AI providers from the app the owner
/// connects it to, Auditus; the owner's sign-in comes from the house once root paired it), with its own secret purpose; the security notices to the owner on. The MCP server, Devices and the AppLink source stay off.
/// </summary>
public static class RatioCommonSettings
{
    public const string AppName = "Ratio";
    public const string TotpIssuer = AppName;

    /// <summary>The name of Ratio's session cookie, without the prefix of the server mode.</summary>
    public const string SessionCookieName = "cogiart_ratio_session";

    /// <summary>On: only the house signs the owner in. Off by default; the server scripts set it when they join Ratio to the house.</summary>
    public const string SignInAtHouseKey = "Auth:SignInAtHouse";

    /// <summary>Above the 60000 characters an app's MCP server sends at most, so a finished long letter is not cut a second time.</summary>
    public const int MaxToolResultChars = 64_000;

    /// <param name="options">The options of CogiArt.Common</param>
    /// <param name="configuration">The app configuration (section <c>Speech</c> and <see cref="SignInAtHouseKey"/>)</param>
    public static void Apply(CogiArtCommonOptions options, IConfiguration configuration)
    {
        options.SupportedUiLanguages = RatioUiLanguages.All;

        options.Speech.Enabled = true;
        RatioSpeechSettings.Bind(configuration, options.Speech);

        options.Llm.Enabled = true;
        options.Llm.CountDailyUsage = true;
        options.Llm.SecretPurpose = DataProtectionSetup.LlmSecretPurpose;
        options.Llm.Tasks = RatioLlmTasks.All;

        options.Auth.Enabled = true;
        options.Auth.CookieName = SessionCookieName;
        options.Auth.SecretPurpose = DataProtectionSetup.AuthSecretPurpose;
        options.Auth.TotpIssuer = TotpIssuer;
        options.Auth.SignInAtHouse = configuration.GetValue(SignInAtHouseKey, false);

        options.McpClient.Enabled = true;
        options.McpClient.SecretPurpose = DataProtectionSetup.McpClientSecretPurpose;
        options.McpClient.AllowedHttpsHosts = [];
        options.McpClient.MaxToolCallsPerRun = RatioOrchestrationOptions.LibraryCallsPerRun;
        options.McpClient.MaxResultChars = MaxToolResultChars;
        options.McpClient.AppPartners =
        [
            new KcMcpClientAppPartner(
                DictorConnection.App, RatioKnownApps.Dictor, RatioKnownApps.DictorServerName, DictorConnection.Tools,
                AllowedTools: DictorConnection.ReadingTools, KeepsOnTextChange: true),
            new KcMcpClientAppPartner(
                AuditusConnection.App, RatioKnownApps.Auditus, RatioKnownApps.AuditusServerName, AuditusConnection.Tools, StaysInside: true,
                AllowedTools: AuditusConnection.Tools, KeepsOnTextChange: true),
            new KcMcpClientAppPartner(
                VisusConnection.App, RatioKnownApps.Visus, RatioKnownApps.VisusServerName, VisusConnection.Tools,
                AllowedTools: VisusConnection.ReadingTools, KeepsOnTextChange: true),
        ];

        options.AppLink.LinkedEnabled = true;
        options.AppLink.SecretPurpose = DataProtectionSetup.AppLinkSecretPurpose;
        options.AppLink.AppName = AppName;

        options.OwnerNotices.Enabled = true;

        options.Mcp.Enabled = false;
        options.Devices.Enabled = false;
    }
}
