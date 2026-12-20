// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.Core;
using Klacks.Common.Api.Hosting;
using Klacks.Regista.Api.Application.Orchestration;
using Klacks.Regista.Api.Domain.Constants;
using Klacks.Regista.Api.Infrastructure.Llm;
using Klacks.Regista.Api.Infrastructure.Llm.Speech;
using Klacks.Regista.Api.Infrastructure.Security;

namespace Klacks.Regista.Api.Infrastructure.Common;

/// <summary>
/// Regista's choices for Klacks.Common, applied inside the <c>AddKlacksCommon</c> callback: the UI languages de/en/fr/it; the local
/// hosting mode (loopback only, the library's host filter and Origin rule on, the owner cookie as the cookie the Origin rule counts);
/// the LLM area on with its own keys and the tasks of <see cref="RegistaLlmTasks"/>; the owner sign-in of the Auth area on (the McpClient
/// area requires it); the McpClient area on with its own token purpose, no https host allowed (only http to loopback, so only apps
/// on this PC) and a call budget per run that holds Regista's tool calls and its job waits together
/// (<see cref="RegistaOrchestrationOptions.LibraryCallsPerRun"/>); the Speech area on for the microphone of the shared bar (its address and
/// key come from <see cref="RegistaSpeechSettings"/>). The MCP server and Devices stay off.
/// </summary>
public static class RegistaCommonSettings
{
    public const string TotpIssuer = "Regista";

    /// <param name="options">The options of Klacks.Common</param>
    /// <param name="configuration">The app configuration (section <c>Speech</c>)</param>
    public static void Apply(KlacksCommonOptions options, IConfiguration configuration)
    {
        options.SupportedUiLanguages = RegistaUiLanguages.All;

        options.Hosting.Mode = KcHostingMode.Local;
        options.Hosting.OriginRuleCookieNames = [options.Auth.CookieName];

        options.Speech.Enabled = true;
        RegistaSpeechSettings.Bind(configuration, options.Speech);

        options.Llm.Enabled = true;
        options.Llm.SecretPurpose = DataProtectionSetup.LlmSecretPurpose;
        options.Llm.Tasks = RegistaLlmTasks.All;

        options.Auth.Enabled = true;
        options.Auth.SecretPurpose = DataProtectionSetup.AuthSecretPurpose;
        options.Auth.TotpIssuer = TotpIssuer;

        options.McpClient.Enabled = true;
        options.McpClient.SecretPurpose = DataProtectionSetup.McpClientSecretPurpose;
        options.McpClient.AllowedHttpsHosts = [];
        options.McpClient.MaxToolCallsPerRun = RegistaOrchestrationOptions.LibraryCallsPerRun;

        options.Mcp.Enabled = false;
        options.Devices.Enabled = false;
    }
}
