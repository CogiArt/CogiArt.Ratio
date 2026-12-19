// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Klacks.Regista.Api.Infrastructure.Security;
using Klacks.Regista.Api.Infrastructure.Storage;

namespace Klacks.Regista.Api.Presentation.Hosting;

/// <summary>
/// Refuses the start of a Windows service whose data would land in the wrong place. The service control manager starts a service in
/// <c>C:\Windows\System32</c> under its own account, so a relative folder would point into the system folder and the
/// <c>%LOCALAPPDATA%</c> default into the service profile. As a service the data root (<see cref="RegistaDataRoot.Key"/>) and the key
/// ring certificate (<see cref="DataProtectionSetup.CertificatePathKey"/>) must be set, and every path setting that is set must be
/// absolute, also the secrets folder (<see cref="SecretFilesConfiguration.DirectoryVariable"/>), which is checked before it is read.
/// Outside a Windows service (console, <c>dotnet run</c>, tests, the owner command line) nothing is checked, so development keeps its
/// defaults. The message names the settings, never their values.
/// </summary>
public static class WindowsServiceStartCheck
{
    public static readonly IReadOnlyList<string> PathKeys =
    [
        RegistaDataRoot.Key,
        DataProtectionSetup.KeyRingPathKey,
        DataProtectionSetup.CertificatePathKey,
    ];

    private const string StartRefusedPrefix = "Regista does not start as a Windows service: ";
    private const string ProblemSeparator = " ";
    private const string DataRootMissingProblem =
        RegistaDataRoot.Key + " must name the absolute data folder of the installation (the default would be the service profile).";
    private const string CertificateMissingProblem =
        DataProtectionSetup.CertificatePathKey + " must name the certificate that protects the key ring (DPAPI for the service account would bind every stored secret to the service profile).";
    private const string RelativePathProblemFormat =
        "{0} must be an absolute path (a service runs in the system folder).";

    /// <summary>One sentence per problem; empty outside a Windows service or when everything is in order.</summary>
    /// <param name="configuration">The application configuration</param>
    /// <param name="secretsDirectory">The value of <see cref="SecretFilesConfiguration.DirectoryVariable"/>, if any</param>
    /// <param name="isWindowsService">True when the process was started by the service control manager</param>
    public static IReadOnlyList<string> FindProblems(IConfiguration configuration, string? secretsDirectory, bool isWindowsService)
    {
        if (!isWindowsService)
        {
            return [];
        }

        var problems = new List<string>();
        if (string.IsNullOrWhiteSpace(configuration[RegistaDataRoot.Key]))
        {
            problems.Add(DataRootMissingProblem);
        }

        if (string.IsNullOrWhiteSpace(configuration[DataProtectionSetup.CertificatePathKey]))
        {
            problems.Add(CertificateMissingProblem);
        }

        problems.AddRange(PathKeys.Where(key => IsRelative(configuration[key])).Select(RelativeProblem));
        if (IsRelative(secretsDirectory))
        {
            problems.Add(RelativeProblem(SecretFilesConfiguration.DirectoryVariable));
        }

        return problems;
    }

    /// <summary>
    /// Stops the start of a service whose secrets folder is relative, before the folder is read (it would be looked up in the system
    /// folder, and the later "does not exist" would hide the reason).
    /// </summary>
    /// <param name="secretsDirectory">The value of <see cref="SecretFilesConfiguration.DirectoryVariable"/>, if any</param>
    /// <param name="isWindowsService">True when the process was started by the service control manager</param>
    public static void ThrowIfSecretsDirectoryRelative(string? secretsDirectory, bool isWindowsService)
    {
        if (isWindowsService && IsRelative(secretsDirectory))
        {
            throw new InvalidOperationException(StartRefusedPrefix + RelativeProblem(SecretFilesConfiguration.DirectoryVariable));
        }
    }

    /// <summary>Stops the start with an exception when <see cref="FindProblems"/> names a problem.</summary>
    /// <param name="configuration">The application configuration</param>
    /// <param name="secretsDirectory">The value of <see cref="SecretFilesConfiguration.DirectoryVariable"/>, if any</param>
    /// <param name="isWindowsService">True when the process was started by the service control manager</param>
    public static void ThrowIfUnfit(IConfiguration configuration, string? secretsDirectory, bool isWindowsService)
    {
        var problems = FindProblems(configuration, secretsDirectory, isWindowsService);
        if (problems.Count > 0)
        {
            throw new InvalidOperationException(StartRefusedPrefix + string.Join(ProblemSeparator, problems));
        }
    }

    private static string RelativeProblem(string key) => string.Format(CultureInfo.InvariantCulture, RelativePathProblemFormat, key);

    private static bool IsRelative(string? value) => !string.IsNullOrWhiteSpace(value) && !Path.IsPathFullyQualified(value);
}
