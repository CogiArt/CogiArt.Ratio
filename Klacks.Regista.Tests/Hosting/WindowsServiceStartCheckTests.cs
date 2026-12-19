// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Regista.Api.Infrastructure.Security;
using Klacks.Regista.Api.Infrastructure.Storage;
using Klacks.Regista.Api.Presentation.Hosting;
using Microsoft.Extensions.Configuration;
using Shouldly;

namespace Klacks.Regista.Tests.Hosting;

/// <summary>
/// As a Windows service the API needs an absolute data root, a key ring certificate and absolute path settings (also the secrets
/// folder); a console start (development, tests, owner command line) is never checked. Messages name the setting, never its value.
/// </summary>
[TestFixture]
public class WindowsServiceStartCheckTests
{
    private const string AbsoluteRoot = @"C:\ProgramData\KlacksRegista\data";
    private const string AbsoluteCertificate = @"C:\ProgramData\KlacksRegista\config\keyring.pfx";
    private const string RelativeValue = @"relative\secret-place";

    [Test]
    public void A_console_start_is_never_checked()
    {
        WindowsServiceStartCheck.FindProblems(Configuration([]), secretsDirectory: null, isWindowsService: false).ShouldBeEmpty();
        WindowsServiceStartCheck.FindProblems(
            Configuration(new() { [RegistaDataRoot.Key] = RelativeValue }), RelativeValue, isWindowsService: false).ShouldBeEmpty();
        Should.NotThrow(() => WindowsServiceStartCheck.ThrowIfSecretsDirectoryRelative(RelativeValue, isWindowsService: false));
    }

    [Test]
    public void A_service_without_a_data_root_is_refused()
    {
        var problems = WindowsServiceStartCheck.FindProblems(
            Configuration(new() { [DataProtectionSetup.CertificatePathKey] = AbsoluteCertificate }), secretsDirectory: null, isWindowsService: true);

        problems.ShouldHaveSingleItem().ShouldContain(RegistaDataRoot.Key);
    }

    [Test]
    public void A_service_without_a_key_ring_certificate_is_refused()
    {
        var problems = WindowsServiceStartCheck.FindProblems(
            Configuration(new() { [RegistaDataRoot.Key] = AbsoluteRoot }), secretsDirectory: null, isWindowsService: true);

        problems.ShouldHaveSingleItem().ShouldContain(DataProtectionSetup.CertificatePathKey);
    }

    [Test]
    public void A_service_with_an_absolute_data_root_and_a_certificate_starts()
    {
        WindowsServiceStartCheck.FindProblems(Fit(), secretsDirectory: @"C:\ProgramData\KlacksRegista\secrets", isWindowsService: true)
            .ShouldBeEmpty();
    }

    [TestCaseSource(nameof(PathKeys))]
    public void A_service_refuses_a_relative_path_setting_and_names_only_the_key(string key)
    {
        var values = new Dictionary<string, string?> { [RegistaDataRoot.Key] = AbsoluteRoot, [DataProtectionSetup.CertificatePathKey] = AbsoluteCertificate };
        values[key] = RelativeValue;

        var problems = WindowsServiceStartCheck.FindProblems(Configuration(values), secretsDirectory: null, isWindowsService: true);

        problems.ShouldHaveSingleItem().ShouldContain(key);
        problems.ShouldAllBe(problem => !problem.Contains(RelativeValue));
    }

    [Test]
    public void A_service_refuses_a_relative_secrets_folder_before_it_is_read()
    {
        WindowsServiceStartCheck.FindProblems(Fit(), RelativeValue, isWindowsService: true)
            .ShouldHaveSingleItem().ShouldContain(SecretFilesConfiguration.DirectoryVariable);

        var exception = Should.Throw<InvalidOperationException>(
            () => WindowsServiceStartCheck.ThrowIfSecretsDirectoryRelative(RelativeValue, isWindowsService: true));
        exception.Message.ShouldContain(SecretFilesConfiguration.DirectoryVariable);
        exception.Message.ShouldNotContain(RelativeValue);
    }

    [Test]
    public void The_refusal_is_an_exception_with_every_problem()
    {
        var configuration = Configuration(new() { [DataProtectionSetup.KeyRingPathKey] = RelativeValue });

        var exception = Should.Throw<InvalidOperationException>(
            () => WindowsServiceStartCheck.ThrowIfUnfit(configuration, secretsDirectory: null, isWindowsService: true));

        exception.Message.ShouldContain(RegistaDataRoot.Key);
        exception.Message.ShouldContain(DataProtectionSetup.CertificatePathKey);
        exception.Message.ShouldContain(DataProtectionSetup.KeyRingPathKey);
        exception.Message.ShouldNotContain(RelativeValue);
    }

    private static IEnumerable<string> PathKeys() => WindowsServiceStartCheck.PathKeys;

    private static IConfiguration Fit() =>
        Configuration(new() { [RegistaDataRoot.Key] = AbsoluteRoot, [DataProtectionSetup.CertificatePathKey] = AbsoluteCertificate });

    private static IConfiguration Configuration(Dictionary<string, string?> values) =>
        new ConfigurationBuilder().AddInMemoryCollection(values).Build();
}
