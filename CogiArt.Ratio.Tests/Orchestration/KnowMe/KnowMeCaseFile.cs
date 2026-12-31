// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using CogiArt.Ratio.Tests.Architecture;

namespace CogiArt.Ratio.Tests.Orchestration.KnowMe;

/// <summary>Reads the invented conversations from the JSON file in the test project's source folder.</summary>
internal static class KnowMeCaseFile
{
    private static readonly string[] RelativePath = ["Orchestration", "KnowMe", "know-me-cases.json"];
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    internal static IReadOnlyList<KnowMeCase> Load() =>
        JsonSerializer.Deserialize<KnowMeCase[]>(File.ReadAllText(Path.Combine([RepositoryPaths.TestsRoot(), .. RelativePath])), Options)
        ?? throw new InvalidOperationException("The file of conversations is empty.");
}
