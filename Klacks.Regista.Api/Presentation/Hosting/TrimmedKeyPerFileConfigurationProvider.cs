// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.Extensions.Configuration.KeyPerFile;

namespace Klacks.Regista.Api.Presentation.Hosting;

/// <summary>
/// Reads one setting per file like <see cref="KeyPerFileConfigurationProvider"/> and removes the line breaks at the end of each
/// value. The framework only removes the line break of the platform it runs on, so a file written with <c>echo</c> (or on another
/// system) would keep a trailing "\n" or "\r\n" in a password and make its use fail without a clear error. Whitespace inside or before a
/// value is kept.
/// </summary>
/// <param name="source">The folder and options of the files</param>
public sealed class TrimmedKeyPerFileConfigurationProvider(KeyPerFileConfigurationSource source) : KeyPerFileConfigurationProvider(source)
{
    private static readonly char[] LineBreaks = ['\r', '\n'];

    /// <summary>Loads the files and removes the line breaks at the end of each value.</summary>
    public override void Load()
    {
        base.Load();
        foreach (var key in Data.Keys.ToArray())
        {
            Data[key] = Data[key]?.TrimEnd(LineBreaks);
        }
    }
}
