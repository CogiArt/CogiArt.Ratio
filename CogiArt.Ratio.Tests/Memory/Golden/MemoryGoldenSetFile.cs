// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using CogiArt.Ratio.Tests.Architecture;

namespace CogiArt.Ratio.Tests.Memory.Golden;

/// <summary>
/// Reads the golden set from its JSON file in the test project's source folder.
/// </summary>
internal static class MemoryGoldenSetFile
{
    internal const string NoEntry = "None";
    private static readonly string[] RelativePath = ["Memory", "Golden", "memory-golden-set.json"];
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    internal static MemoryGoldenSet Load() =>
        JsonSerializer.Deserialize<MemoryGoldenSet>(File.ReadAllText(Path.Combine([RepositoryPaths.TestsRoot(), .. RelativePath])), Options)
        ?? throw new InvalidOperationException("The golden set file is empty.");
}
