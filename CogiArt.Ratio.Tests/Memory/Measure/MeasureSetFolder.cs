// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;

namespace CogiArt.Ratio.Tests.Memory.Measure;

/// <summary>
/// Reads a golden-set folder: <c>memories.json</c> and <c>filler.json</c> are the entries, <c>questions.json</c> the questions with
/// their expected entry, <c>unrelated.json</c> the foreign questions.
/// </summary>
internal static class MeasureSetFolder
{
    internal static MeasureSet Read(string folder)
    {
        var items = Entries(folder, "memories.json", "memories").Concat(Entries(folder, "filler.json", "filler"))
            .Select(entry => new MeasureItem(
                Text(entry, "id"), Text(entry, "text"), Text(entry, "quote"), Text(entry, "kind"),
                Optional(entry, "pair"), Optional(entry, "pair_type")))
            .ToList();
        var questions = Entries(folder, "questions.json", "questions")
            .Select(entry => new MeasureQuestion(Text(entry, "lang"), Text(entry, "query"), Strings(entry, "expected"), Strings(entry, "tags")))
            .Concat(Entries(folder, "unrelated.json", "requests")
                .Select(entry => new MeasureQuestion(
                    Text(entry, "lang"), Text(entry, "query"), [], [],
                    entry.TryGetProperty("homonym", out var homonym) && homonym.ValueKind == JsonValueKind.True)))
            .ToList();
        return new MeasureSet(items, questions);
    }

    private static List<JsonElement> Entries(string folder, string file, string property)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(folder, file)));
        return document.RootElement.GetProperty(property).EnumerateArray().Select(entry => entry.Clone()).ToList();
    }

    private static string? Optional(JsonElement entry, string property) =>
        entry.TryGetProperty(property, out var value) ? value.GetString() : null;

    private static string Text(JsonElement entry, string property) => entry.GetProperty(property).GetString()!;

    private static List<string> Strings(JsonElement entry, string property) =>
        entry.GetProperty(property).EnumerateArray().Select(value => value.GetString()!).ToList();
}
