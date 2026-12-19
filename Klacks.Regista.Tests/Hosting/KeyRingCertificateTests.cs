// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Klacks.Regista.Api.Infrastructure.Security;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Klacks.Regista.Tests.Hosting;

/// <summary>
/// With a configured certificate the key ring encrypts every key with it (the key file names the certificate decryptor) and reads it
/// back, also in a second start with a fresh service provider; a certificate that cannot be used stops the start, and the message names
/// the setting, never the password. Without a certificate the development default (DPAPI on Windows) is unchanged.
/// </summary>
[TestFixture]
public class KeyRingCertificateTests
{
    private const string Password = "test-certificate-password-7e19";
    private const string CertificateDecryptorMarker = "EncryptedXmlDecryptor";
    private const string DpapiDecryptorMarker = "DpapiXmlDecryptor";
    private const string KeyFilePattern = "key-*.xml";
    private const string Purpose = "Klacks.Regista.Tests.KeyRing";
    private const string Secret = "a stored provider key";
    private const int RsaKeyBits = 2048;

    private string _folder = null!;
    private string _keyRing = null!;
    private string _certificate = null!;

    [SetUp]
    public void SetUp()
    {
        _folder = Path.Combine(Path.GetTempPath(), $"regista-keyring-cert-{Guid.NewGuid():N}");
        _keyRing = Path.Combine(_folder, "keyring");
        _certificate = Path.Combine(_folder, "keyring.pfx");
        Directory.CreateDirectory(_folder);
        using var rsa = RSA.Create(RsaKeyBits);
        var request = new CertificateRequest("CN=Regista key ring test", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddYears(1));
        File.WriteAllBytes(_certificate, certificate.Export(X509ContentType.Pkcs12, Password));
    }

    [TearDown]
    public void TearDown() => Directory.Delete(_folder, recursive: true);

    [Test]
    public void A_configured_certificate_protects_every_key_and_reads_it_back_after_a_restart()
    {
        var settings = new Dictionary<string, string?>
        {
            [DataProtectionSetup.KeyRingPathKey] = _keyRing,
            [DataProtectionSetup.CertificatePathKey] = _certificate,
            [DataProtectionSetup.CertificatePasswordKey] = Password,
        };

        var protectedText = Protector(settings).Protect(Secret);

        Protector(settings).Unprotect(protectedText).ShouldBe(Secret);
        var keyFiles = Directory.GetFiles(_keyRing, KeyFilePattern);
        keyFiles.ShouldNotBeEmpty();
        keyFiles.ShouldAllBe(file => File.ReadAllText(file).Contains(CertificateDecryptorMarker));
    }

    [TestCase("wrong-password")]
    [TestCase("")]
    public void A_certificate_that_cannot_be_opened_stops_the_start_without_naming_the_password(string password)
    {
        var settings = new Dictionary<string, string?>
        {
            [DataProtectionSetup.KeyRingPathKey] = _keyRing,
            [DataProtectionSetup.CertificatePathKey] = _certificate,
            [DataProtectionSetup.CertificatePasswordKey] = password,
        };

        var exception = Should.Throw<InvalidOperationException>(() => Protector(settings));

        exception.Message.ShouldContain(DataProtectionSetup.CertificatePathKey);
        exception.Message.ShouldNotContain(Password);
    }

    [Test]
    public void A_missing_certificate_file_stops_the_start()
    {
        var settings = new Dictionary<string, string?>
        {
            [DataProtectionSetup.KeyRingPathKey] = _keyRing,
            [DataProtectionSetup.CertificatePathKey] = Path.Combine(_folder, "missing.pfx"),
        };

        Should.Throw<InvalidOperationException>(() => Protector(settings)).Message.ShouldBe(KeyRingCertificate.UnusableProblem);
    }

    [Test]
    public void Without_a_certificate_windows_keeps_dpapi()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Ignore("DPAPI exists on Windows only.");
            return;
        }

        Protector(new Dictionary<string, string?> { [DataProtectionSetup.KeyRingPathKey] = _keyRing }).Protect(Secret);

        Directory.GetFiles(_keyRing, KeyFilePattern).ShouldAllBe(file => File.ReadAllText(file).Contains(DpapiDecryptorMarker));
    }

    private static IDataProtector Protector(Dictionary<string, string?> settings)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        return new ServiceCollection().AddRegistaDataProtection(configuration).BuildServiceProvider()
            .GetRequiredService<IDataProtectionProvider>().CreateProtector(Purpose);
    }
}
