// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Infrastructure.Storage;

/// <summary>
/// The one folder below which Ratio keeps its local data: <see cref="Key"/> (an installation sets an absolute folder such as
/// <c>C:\ProgramData\CogiArtRatio\data</c>) or, when it is not set, <c>%LOCALAPPDATA%\CogiArt.Ratio</c> of the running account (the
/// development default). Below it live the Data Protection key ring (<see cref="KeyRingFolder"/>) and the library's file
/// <c>instance-secret</c> of the desktop shell's identity ping; Ratio writes nothing else there (no file log, no uploads; the setup
/// code file of the library is off in the local mode). The specific
/// setting of a place still wins over the data root. Taken from Dictor's <c>DictorDataRoot</c>.
/// </summary>
public static class RatioDataRoot
{
    public const string Key = "Ratio:DataRoot";
    public const string KeyRingFolder = "keyring";

    private const string ApplicationFolderName = "CogiArt.Ratio";

    /// <summary>The data root: the configured folder (made absolute), else the default below the local application data folder.</summary>
    /// <param name="configured">The value of <see cref="Key"/>; null or blank for the default</param>
    public static string Resolve(string? configured)
    {
        if (!string.IsNullOrWhiteSpace(configured))
        {
            return Path.GetFullPath(configured);
        }

        var localData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrWhiteSpace(localData))
        {
            throw new InvalidOperationException(
                $"The local application data folder is not available; set {Key} to the data folder of the installation.");
        }

        return Path.Combine(localData, ApplicationFolderName);
    }

    /// <summary>The path of one place: its specific setting (made absolute) when set, else its fixed name below the data root.</summary>
    /// <param name="configuration">The application configuration; supplies the specific setting and <see cref="Key"/></param>
    /// <param name="specificKey">The key of the place's specific setting, e.g. <c>Security:KeyRingPath</c></param>
    /// <param name="entryName">The fixed name of the place below the data root</param>
    public static string PathOf(IConfiguration configuration, string specificKey, string entryName)
    {
        var specific = configuration[specificKey];
        return string.IsNullOrWhiteSpace(specific)
            ? Path.Combine(Resolve(configuration[Key]), entryName)
            : Path.GetFullPath(specific);
    }
}
