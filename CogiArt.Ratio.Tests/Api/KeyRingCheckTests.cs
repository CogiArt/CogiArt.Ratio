// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using CogiArt.Common.Api.Hosting;
using CogiArt.Common.Api.Llm.Settings;
using CogiArt.Ratio.Api.Infrastructure.Common;
using CogiArt.Ratio.Api.Infrastructure.Persistence;
using CogiArt.Ratio.Api.Infrastructure.Security;
using CogiArt.Ratio.Api.Infrastructure.Storage;
using CogiArt.Ratio.Api.Presentation.Hosting;
using CogiArt.Ratio.Tests.Integration;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Ratio.Tests.Api;

/// <summary>
/// <c>--check-key-ring</c> with the settings of a server: whether this release can open what an installation has. What the command does in
/// general is tested in the library.
/// </summary>
[TestFixture]
public class KeyRingCheckTests
{
    private const string ApplicationName = "CogiArt.Ratio";
    private const string LlmPurpose = "CogiArt.Ratio.Llm.Keys.v1";
    private const string CertificatePassword = "test-certificate-password-52be";
    private const int RsaKeyBits = 2048;
    private static readonly TimeSpan Deadline = TimeSpan.FromSeconds(60);

    private string _folder = null!;
    private string _certificate = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _folder = Directory.CreateTempSubdirectory("ratio-key-ring-check-").FullName;
        _certificate = NewCertificate("keyring.pfx");
    }

    [TearDown]
    public void TearDown() => Directory.Delete(_folder, recursive: true);

    [Test]
    public async Task A_fresh_installation_is_empty_and_stays_so()
    {
        (await CheckAsync()).ShouldBe((KcKeyRingCheckCommandLine.EmptyExitCode, KcKeyRingCheckCommandLine.Empty));

        Directory.GetFileSystemEntries(_folder).ShouldBe([_certificate]);
    }

    [Test]
    public async Task The_key_ring_and_a_provider_key_of_this_installation_are_yes()
    {
        await StoreProviderKeyAsync(ApplicationName, LlmPurpose);

        (await CheckAsync()).ShouldBe((KcKeyRingCheckCommandLine.YesExitCode, KcKeyRingCheckCommandLine.Yes));
    }

    [Test]
    public async Task Another_certificate_is_no()
    {
        await StoreProviderKeyAsync(ApplicationName, LlmPurpose);
        _certificate = NewCertificate("other.pfx");

        (await CheckAsync()).ShouldBe((KcKeyRingCheckCommandLine.NoExitCode, KcKeyRingCheckCommandLine.No));
    }

    [TestCase("CogiArt.Other", LlmPurpose)]
    [TestCase(ApplicationName, "CogiArt.Ratio.Llm.Keys.v0")]
    public async Task A_provider_key_stored_under_another_name_or_purpose_is_no(string applicationName, string purpose)
    {
        await StoreProviderKeyAsync(applicationName, purpose);

        (await CheckAsync()).ShouldBe((KcKeyRingCheckCommandLine.NoExitCode, KcKeyRingCheckCommandLine.No));
    }

    [TestCase(false)]
    [TestCase(true)]
    public void Every_area_that_stores_a_secret_is_checked_with_the_sign_in_of_the_start(bool signInAtHouse)
    {
        var builder = WebApplication.CreateBuilder([.. Settings(), $"--{RatioCommonSettings.SignInAtHouseKey}={signInAtHouse}"]);
        var check = new KcKeyRingCheckSetup();

        RatioKeyRingCheck.Configure(builder, check);

        check.Common.Llm.SecretPurpose.ShouldBe(DataProtectionSetup.LlmSecretPurpose);
        check.Common.Auth.SecretPurpose.ShouldBe(DataProtectionSetup.AuthSecretPurpose);
        check.Common.McpClient.SecretPurpose.ShouldBe(DataProtectionSetup.McpClientSecretPurpose);
        check.Common.Auth.SignInAtHouse.ShouldBe(signInAtHouse);
        check.Common.AppLink.SecretPurpose.ShouldBe(DataProtectionSetup.AppLinkSecretPurpose);
    }

    [Test]
    public async Task The_program_itself_answers_with_one_word_and_does_not_start()
    {
        await StoreProviderKeyAsync(ApplicationName, LlmPurpose);
        var start = new ProcessStartInfo("dotnet", [typeof(Program).Assembly.Location, KcKeyRingCheckCommandLine.CheckSwitch, .. Settings()])
        {
            RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = _folder,
        };
        using var process = Process.Start(start).ShouldNotBeNull();
        using var deadline = new CancellationTokenSource(Deadline);
        try
        {
            var output = await process.StandardOutput.ReadToEndAsync(deadline.Token);
            await process.WaitForExitAsync(deadline.Token);

            output.ShouldBe(KcKeyRingCheckCommandLine.Yes + Environment.NewLine);
            process.ExitCode.ShouldBe(KcKeyRingCheckCommandLine.YesExitCode);
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            throw;
        }
    }

    private async Task<(int ExitCode, string Word)> CheckAsync()
    {
        using var output = new StringWriter();
        var exitCode = await KcKeyRingCheckCommandLine.RunAsync(
            [KcKeyRingCheckCommandLine.CheckSwitch, .. Settings()], RatioKeyRingCheck.Configure, output);
        return (exitCode, output.ToString().Trim());
    }

    private string[] Settings() =>
    [
        $"--{RatioHostingMode.ModeKey}=Server",
        $"--{RatioHostingMode.PublicOriginKey}=https://ratio.example.org",
        $"--{RatioDataRoot.Key}={Path.Combine(_folder, "data")}",
        $"--{DataProtectionSetup.KeyRingPathKey}={KeyRing}",
        $"--{DataProtectionSetup.CertificatePathKey}={_certificate}",
        $"--{DataProtectionSetup.CertificatePasswordKey}={CertificatePassword}",
        $"--ConnectionStrings:{RatioDatabaseSetup.ConnectionStringName}={TestDatabase.ConnectionString}",
    ];

    private string KeyRing => Path.Combine(_folder, "keyring");

    private async Task StoreProviderKeyAsync(string applicationName, string purpose)
    {
        using var certificate = X509CertificateLoader.LoadPkcs12FromFile(_certificate, CertificatePassword);
        var services = new ServiceCollection();
        services.AddDataProtection().SetApplicationName(applicationName).PersistKeysToFileSystem(new DirectoryInfo(KeyRing))
            .ProtectKeysWithCertificate(certificate).UnprotectKeysWithAnyCertificate(certificate);
        await using var provider = services.BuildServiceProvider();
        await using var context = TestDatabase.CreateContext();
        context.Add(new LlmProviderSetting
        {
            Id = Guid.NewGuid(), ProviderId = "example", ProviderName = "Example",
            ProtectedApiKey = provider.GetRequiredService<IDataProtectionProvider>().CreateProtector(purpose).Protect("sk-test"),
        });
        await context.SaveChangesAsync();
    }

    private string NewCertificate(string fileName)
    {
        var path = Path.Combine(_folder, fileName);
        using var rsa = RSA.Create(RsaKeyBits);
        var request = new CertificateRequest("CN=Ratio key ring check test", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var created = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddYears(1));
        File.WriteAllBytes(path, created.Export(X509ContentType.Pkcs12, CertificatePassword));
        return path;
    }
}
