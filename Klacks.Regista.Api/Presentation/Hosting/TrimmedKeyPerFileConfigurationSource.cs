// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.Extensions.Configuration.KeyPerFile;

namespace Klacks.Regista.Api.Presentation.Hosting;

/// <summary>
/// A key-per-file source whose values lose their trailing line breaks (<see cref="TrimmedKeyPerFileConfigurationProvider"/>).
/// </summary>
/// <param name="files">The folder and options of the files</param>
public sealed class TrimmedKeyPerFileConfigurationSource(KeyPerFileConfigurationSource files) : IConfigurationSource
{
    public IConfigurationProvider Build(IConfigurationBuilder builder) => new TrimmedKeyPerFileConfigurationProvider(files);
}
