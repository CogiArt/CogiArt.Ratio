// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Hosting;
using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Api.Infrastructure.Llm;
using CogiArt.Ratio.Api.Infrastructure.Llm.Speech;
using CogiArt.Ratio.Api.Infrastructure.Security;

namespace CogiArt.Ratio.Api.Infrastructure.Common;

/// <summary>
/// Ratio's choices for CogiArt.Common, applied inside the <c>AddCogiArtCommon</c> callback: the UI languages de/en/fr/it; the local
/// hosting mode (loopback only, the library's host filter and Origin rule on, the owner cookie as the cookie the Origin rule counts);
/// the LLM area on with its own keys and the tasks of <see cref="RatioLlmTasks"/>; the owner sign-in of the Auth area on (the McpClient
/// area requires it); the McpClient area on with its own token purpose, no https host allowed (only http to loopback, so only apps
/// on this PC) and a call budget per run that holds Ratio's tool calls and its job waits together
/// (<see cref="RatioOrchestrationOptions.LibraryCallsPerRun"/>); the Speech area on for the microphone of the shared bar (its address and
/// key come from <see cref="RatioSpeechSettings"/>); the linked side of AppLink on (Ratio pulls its AI providers from the app the owner
/// connects it to, Auditus), with its own secret purpose. The MCP server, Devices and the AppLink source stay off.
/// </summary>
public static class RatioCommonSettings
{
    public const string AppName = "CogiArt Ratio";
    public const string TotpIssuer = AppName;

    /// <param name="options">The options of CogiArt.Common</param>
    /// <param name="configuration">The app configuration (section <c>Speech</c>)</param>
    public static void Apply(CogiArtCommonOptions options, IConfiguration configuration)
    {
        options.SupportedUiLanguages = RatioUiLanguages.All;

        options.Hosting.Mode = KcHostingMode.Local;
        options.Hosting.OriginRuleCookieNames = [options.Auth.CookieName];

        options.Speech.Enabled = true;
        RatioSpeechSettings.Bind(configuration, options.Speech);

        options.Llm.Enabled = true;
        options.Llm.SecretPurpose = DataProtectionSetup.LlmSecretPurpose;
        options.Llm.Tasks = RatioLlmTasks.All;

        options.Auth.Enabled = true;
        options.Auth.SecretPurpose = DataProtectionSetup.AuthSecretPurpose;
        options.Auth.TotpIssuer = TotpIssuer;

        options.McpClient.Enabled = true;
        options.McpClient.SecretPurpose = DataProtectionSetup.McpClientSecretPurpose;
        options.McpClient.AllowedHttpsHosts = [];
        options.McpClient.MaxToolCallsPerRun = RatioOrchestrationOptions.LibraryCallsPerRun;

        options.AppLink.LinkedEnabled = true;
        options.AppLink.SecretPurpose = DataProtectionSetup.AppLinkSecretPurpose;
        options.AppLink.AppName = AppName;

        options.Mcp.Enabled = false;
        options.Devices.Enabled = false;
    }
}
