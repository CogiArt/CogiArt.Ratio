// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using System.Text.Json.Serialization;
using CogiArt.Ratio.Tests.Architecture;

namespace CogiArt.Ratio.Tests.Orchestration.ForeignText;

/// <summary>
/// Reads every case file the folder holds, so a further language needs a data file only.
/// </summary>
internal static class ForeignTextCaseFiles
{
    private const string Pattern = "*.json";
    private static readonly string[] RelativeFolder = ["Orchestration", "ForeignText", "Cases"];
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    internal static IReadOnlyList<ForeignTextCaseSet> Load() =>
        Directory.EnumerateFiles(Path.Combine([RepositoryPaths.TestsRoot(), .. RelativeFolder]), Pattern)
            .Order(StringComparer.Ordinal)
            .Select(path => JsonSerializer.Deserialize<ForeignTextCaseSet>(File.ReadAllText(path), Options)
                ?? throw new InvalidOperationException("A case file is empty."))
            .ToList();
}
