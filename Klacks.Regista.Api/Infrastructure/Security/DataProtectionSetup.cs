// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.AspNetCore.DataProtection;

namespace Klacks.Regista.Api.Infrastructure.Security;

/// <summary>
/// Configures the one Data Protection key ring of Regista (application name <c>Klacks.Regista</c>). It protects the stored LLM
/// provider keys (<see cref="LlmSecretPurpose"/>), the authenticator secrets of the owner sign-in (<see cref="AuthSecretPurpose"/>) and
/// the access tokens of the other apps Regista connects to (<see cref="McpClientSecretPurpose"/>). The three purposes differ, so a
/// stored value opens only for what it was stored as.
/// </summary>
public static class DataProtectionSetup
{
    public const string KeyRingPathKey = "Security:KeyRingPath";
    public const string LlmSecretPurpose = "Klacks.Regista.Llm.Keys.v1";
    public const string AuthSecretPurpose = "Klacks.Regista.Auth.v1";
    public const string McpClientSecretPurpose = "Klacks.Regista.McpClient.Tokens.v1";

    private const string ApplicationName = "Klacks.Regista";
    private const string KeyRingFolderName = "keyring";

    /// <summary>
    /// Registers the key ring in the folder from <c>Security:KeyRingPath</c>, or in <c>%LOCALAPPDATA%\Klacks.Regista\keyring</c> of the
    /// current user. On Windows the keys are encrypted with DPAPI for the current user; on other systems the folder itself is the
    /// protection.
    /// </summary>
    /// <param name="services">The service collection that receives Data Protection</param>
    /// <param name="configuration">Application configuration; supplies the key ring folder</param>
    public static IServiceCollection AddRegistaDataProtection(this IServiceCollection services, IConfiguration configuration)
    {
        var builder = services.AddDataProtection()
            .SetApplicationName(ApplicationName)
            .PersistKeysToFileSystem(new DirectoryInfo(ResolveKeyRingPath(configuration[KeyRingPathKey])));

        if (OperatingSystem.IsWindows())
        {
            builder.ProtectKeysWithDpapi();
        }

        return services;
    }

    internal static string ResolveKeyRingPath(string? configuredPath)
    {
        if (!string.IsNullOrWhiteSpace(configuredPath))
        {
            return configuredPath;
        }

        var localData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrWhiteSpace(localData))
        {
            throw new InvalidOperationException(
                $"The local application data folder is not available; set {KeyRingPathKey} to a folder outside the working copy.");
        }

        return Path.Combine(localData, ApplicationName, KeyRingFolderName);
    }
}
