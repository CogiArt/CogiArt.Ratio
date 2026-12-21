// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Infrastructure.Persistence;
using CogiArt.Ratio.Api.Infrastructure.Security;
using CogiArt.Ratio.Api.Infrastructure.Storage;
using CogiArt.Ratio.Api.Presentation.Hosting;
using Microsoft.Extensions.Configuration;
using Shouldly;

namespace CogiArt.Ratio.Tests.Hosting;

/// <summary>
/// The secrets folder Atrium writes for an installed Ratio (one file per setting) is read without a code change:
/// <c>ConnectionStrings__Default</c> (own role on Atrium's PostgreSQL, database <c>regista</c>), the key ring certificate password and the
/// data root. Files Ratio does not use (<c>Atrium__BackupKey</c>, a <c>Speech__</c> setting while speech is off) are tolerated. A file
/// wins over appsettings, a trailing line break is removed, a missing folder stops the start without naming it, and no folder leaves the
/// configuration unchanged.
/// </summary>
[TestFixture]
public class SecretFilesConfigurationTests
{
    private const string AtriumConnectionString = "Host=127.0.0.1;Port=5580;Database=regista;Username=regista;Password=from-atrium";
    private const string CertificatePassword = "certificate-password-of-ratio";
    private const string BackupKey = "backup-key-that-ratio-never-reads";
    private const string DataRoot = @"C:\ProgramData\CogiArtRatio\data";
    private const string DevelopmentConnectionString = "Host=localhost;Port=5434;Database=regista;Username=postgres;Password=admin";

    private string _folder = null!;

    [SetUp]
    public void SetUp()
    {
        _folder = Path.Combine(Path.GetTempPath(), $"ratio-secrets-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_folder);
    }

    [TearDown]
    public void TearDown() => Directory.Delete(_folder, recursive: true);

    [Test]
    public void Atrium_written_files_supply_the_connection_string_the_certificate_password_and_the_data_root()
    {
        Write("ConnectionStrings__Default", AtriumConnectionString + "\r\n");
        Write("Security__KeyRingCertificatePassword", CertificatePassword + "\n");
        Write("Ratio__DataRoot", DataRoot);

        var configuration = Build(_folder);

        var connectionString = configuration.GetConnectionString(RatioDatabaseSetup.ConnectionStringName);
        connectionString.ShouldBe(AtriumConnectionString);
        RatioDatabaseName.Require(connectionString).ShouldBe(AtriumConnectionString);
        configuration[DataProtectionSetup.CertificatePasswordKey].ShouldBe(CertificatePassword);
        configuration[RatioDataRoot.Key].ShouldBe(DataRoot);
    }

    [Test]
    public void Files_ratio_does_not_use_are_tolerated()
    {
        Write("ConnectionStrings__Default", AtriumConnectionString);
        Write("Atrium__BackupKey", BackupKey + "\n");
        Write("Speech__ApiKey", "unused-speech-key");

        var configuration = Build(_folder);

        configuration.GetConnectionString(RatioDatabaseSetup.ConnectionStringName).ShouldBe(AtriumConnectionString);
    }

    [Test]
    public void Without_a_folder_the_configuration_is_unchanged()
    {
        Build(null).GetConnectionString(RatioDatabaseSetup.ConnectionStringName).ShouldBe(DevelopmentConnectionString);
        Build("  ").GetConnectionString(RatioDatabaseSetup.ConnectionStringName).ShouldBe(DevelopmentConnectionString);
    }

    [Test]
    public void A_named_folder_that_does_not_exist_stops_the_start_without_naming_it()
    {
        var missing = Path.Combine(_folder, "missing");

        var exception = Should.Throw<InvalidOperationException>(() => Build(missing));

        exception.Message.ShouldContain(SecretFilesConfiguration.DirectoryVariable);
        exception.Message.ShouldNotContain(missing);
    }

    [Test]
    public void Whitespace_inside_or_before_a_value_is_kept()
    {
        Write("Security__KeyRingCertificatePassword", " pass with spaces \n");

        Build(_folder)[DataProtectionSetup.CertificatePasswordKey].ShouldBe(" pass with spaces ");
    }

    private void Write(string name, string value) => File.WriteAllText(Path.Combine(_folder, name), value);

    private static IConfiguration Build(string? folder) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:Default"] = DevelopmentConnectionString })
            .AddRatioSecretFiles(folder)
            .Build();
}
