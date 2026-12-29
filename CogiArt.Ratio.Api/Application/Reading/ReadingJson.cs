// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;

namespace CogiArt.Ratio.Api.Application.Reading;

/// <summary>Reads a model answer of the reading as the measured scripts did: one surrounding json code fence is taken off, then strict JSON.</summary>
public static class ReadingJson
{
    private const string OpeningFence = "```json";
    private const string ClosingFence = "```";

    /// <param name="answer">The model's answer</param>
    /// <returns>The root object, or null when the answer is no JSON object or names a key twice</returns>
    public static JsonElement? Object(string? answer)
    {
        var text = (answer ?? string.Empty).Trim();
        if (text.StartsWith(OpeningFence, StringComparison.Ordinal))
        {
            text = text[OpeningFence.Length..];
        }

        if (text.EndsWith(ClosingFence, StringComparison.Ordinal))
        {
            text = text[..^ClosingFence.Length];
        }

        try
        {
            using var document = JsonDocument.Parse(text);
            var root = document.RootElement;
            return root.ValueKind == JsonValueKind.Object && UniqueKeys(root) ? root.Clone() : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <param name="element">A JSON object</param>
    public static bool UniqueKeys(JsonElement element)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        return element.EnumerateObject().All(property => names.Add(property.Name));
    }
}
