// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Infrastructure.Storage;
using Microsoft.AspNetCore.DataProtection;

namespace CogiArt.Ratio.Api.Infrastructure.Security;

/// <summary>
/// Configures the one Data Protection key ring of Ratio (application name <c>CogiArt.Ratio</c>). It protects the stored LLM
/// provider keys (<see cref="LlmSecretPurpose"/>), the authenticator secrets of the owner sign-in (<see cref="AuthSecretPurpose"/>),
/// the access tokens of the other apps Ratio connects to (<see cref="McpClientSecretPurpose"/>) and the token and key of the link to
/// the app that manages the AI providers (<see cref="AppLinkSecretPurpose"/>). The four purposes differ, so a stored value opens only
/// for what it was stored as.
/// </summary>
public static class DataProtectionSetup
{
    public const string KeyRingPathKey = "Security:KeyRingPath";
    public const string CertificatePathKey = "Security:KeyRingCertificatePath";
    public const string CertificatePasswordKey = "Security:KeyRingCertificatePassword";
    public const string LlmSecretPurpose = "CogiArt.Ratio.Llm.Keys.v1";
    public const string AuthSecretPurpose = "CogiArt.Ratio.Auth.v1";
    public const string McpClientSecretPurpose = "CogiArt.Ratio.McpClient.Tokens.v1";

    public const string AppLinkSecretPurpose = "CogiArt.Ratio.AppLink.v1";

    private const string ApplicationName = "CogiArt.Ratio";

    /// <summary>
    /// Registers the key ring in the folder from <c>Security:KeyRingPath</c>, or in <c>keyring</c> below the data root
    /// (<see cref="RatioDataRoot"/>; by default <c>%LOCALAPPDATA%\CogiArt.Ratio\keyring</c> of the current user). With a certificate
    /// in <see cref="CertificatePathKey"/> (a PKCS#12 file with an RSA private key, its password in <see cref="CertificatePasswordKey"/>)
    /// every new key is encrypted with that certificate and read back with it, so the key ring does not depend on a user profile and a
    /// copy of the folder alone opens nothing; an installed Windows service must use this (<c>WindowsServiceStartCheck</c>). A configured
    /// certificate that cannot be used stops the start; there is no silent fallback. Without a certificate (development), on Windows the
    /// keys are encrypted with DPAPI for the current user; on other systems the folder itself is the protection.
    /// </summary>
    /// <param name="services">The service collection that receives Data Protection</param>
    /// <param name="configuration">Application configuration; supplies the key ring folder and the optional certificate</param>
    public static IServiceCollection AddRatioDataProtection(this IServiceCollection services, IConfiguration configuration)
    {
        var certificatePath = configuration[CertificatePathKey];
        var builder = services.AddDataProtection()
            .SetApplicationName(ApplicationName)
            .PersistKeysToFileSystem(new DirectoryInfo(ResolveKeyRingPath(configuration)));

        if (!string.IsNullOrWhiteSpace(certificatePath))
        {
            var certificate = KeyRingCertificate.Load(certificatePath, configuration[CertificatePasswordKey])
                ?? throw new InvalidOperationException(KeyRingCertificate.UnusableProblem);
            builder.ProtectKeysWithCertificate(certificate).UnprotectKeysWithAnyCertificate(certificate);
        }
        else if (OperatingSystem.IsWindows())
        {
            builder.ProtectKeysWithDpapi();
        }

        return services;
    }

    /// <summary>The key ring folder: <c>Security:KeyRingPath</c> when set, else <c>keyring</c> below the data root.</summary>
    /// <param name="configuration">Supplies <c>Security:KeyRingPath</c> and the data root</param>
    internal static string ResolveKeyRingPath(IConfiguration configuration) =>
        RatioDataRoot.PathOf(configuration, KeyRingPathKey, RatioDataRoot.KeyRingFolder);
}
