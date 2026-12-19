// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.Extensions.Configuration.KeyPerFile;
using Microsoft.Extensions.FileProviders;

namespace Klacks.Regista.Api.Presentation.Hosting;

/// <summary>
/// Reads settings from a folder with one file per setting (the file name is the setting with "__" between its parts, for example
/// <c>ConnectionStrings__Default</c>), as Atrium's <c>register-app --secrets-out</c> writes them for an installed Regista (its own
/// database role, its backup key) and as the setup adds the key ring certificate password. Off unless the environment variable
/// <see cref="DirectoryVariable"/> names a folder; a named folder that does not exist stops the start. Added last, so a file wins over the
/// environment and over <c>appsettings</c>. Files Regista does not use (for example <c>Atrium__BackupKey</c>) are loaded like any other
/// setting and never read. Line breaks at the end of a value are removed (a file written with <c>echo</c> ends with one); other whitespace
/// is kept. Values are never logged. Taken from Pennino's <c>SecretFilesConfiguration</c>.
/// </summary>
public static class SecretFilesConfiguration
{
    public const string DirectoryVariable = "REGISTA_SECRETS_DIRECTORY";

    private const string MissingFolderMessage = DirectoryVariable + " names a folder that does not exist.";

    /// <param name="configuration">The configuration being built</param>
    /// <param name="directory">The folder; when null or blank, nothing is added</param>
    public static IConfigurationBuilder AddRegistaSecretFiles(this IConfigurationBuilder configuration, string? directory)
    {
        if (string.IsNullOrWhiteSpace(directory))
        {
            return configuration;
        }

        if (!Directory.Exists(directory))
        {
            throw new InvalidOperationException(MissingFolderMessage);
        }

        var files = new KeyPerFileConfigurationSource
        {
            FileProvider = new PhysicalFileProvider(Path.GetFullPath(directory)),
            Optional = false,
            ReloadOnChange = false,
        };
        return configuration.Add(new TrimmedKeyPerFileConfigurationSource(files));
    }
}
