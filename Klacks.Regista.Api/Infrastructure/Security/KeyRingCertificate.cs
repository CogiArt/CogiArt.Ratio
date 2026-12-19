// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace Klacks.Regista.Api.Infrastructure.Security;

/// <summary>
/// Loads the certificate that protects the key ring of an installation: a PKCS#12 file with an RSA private key and its password
/// (empty for none). A file that is missing, unreadable, opened with a wrong password or without an RSA private key gives null; the text
/// <see cref="UnusableProblem"/> names the setting, never the password or the file's content. Taken from Pennino's
/// <c>KeyRingCertificate</c> (itself from Distill's <c>KeyRingProtectionCheck.Load</c>).
/// </summary>
public static class KeyRingCertificate
{
    public const string UnusableProblem =
        "The key ring certificate (" + DataProtectionSetup.CertificatePathKey + ") cannot be read with its password, or holds no RSA private key.";

    /// <param name="certificatePath">The certificate file (PKCS#12)</param>
    /// <param name="certificatePassword">Its password; empty or null for none</param>
    public static X509Certificate2? Load(string certificatePath, string? certificatePassword)
    {
        X509Certificate2? certificate = null;
        try
        {
            certificate = X509CertificateLoader.LoadPkcs12FromFile(
                certificatePath, string.IsNullOrEmpty(certificatePassword) ? null : certificatePassword, X509KeyStorageFlags.EphemeralKeySet);
            using var key = certificate.GetRSAPrivateKey();
            if (key is not null)
            {
                return certificate;
            }

            certificate.Dispose();
            return null;
        }
        catch (Exception exception) when (exception is CryptographicException or IOException or UnauthorizedAccessException or ArgumentException)
        {
            certificate?.Dispose();
            return null;
        }
    }
}
