// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace CogiArt.Ratio.Api.Application.Reading;

/// <summary>Reads a model answer of the reading as the measured scripts did: one surrounding json code fence is taken off, then strict JSON.</summary>
public static partial class ReadingJson
{
    private const string OpeningFence = "```json";
    private const string EscapeFormat = "\\u{0:x4}";
    private const string ClosingFence = "```";

    /// <param name="answer">The model's answer</param>
    /// <returns>The root object, or null when the answer is no JSON object or names a key twice</returns>
    public static JsonElement? Object(string? answer)
    {
        var text = LoneSurrogate().Replace((answer ?? string.Empty).Trim(), match => Escaped(match.Value[0]));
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
    /// <returns>False when a key comes twice or cannot be read</returns>
    public static bool UniqueKeys(JsonElement element)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        try
        {
            return element.EnumerateObject().All(property => names.Add(property.Name));
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }

    /// <param name="value">A JSON value</param>
    /// <returns>Its text; null when it is no string, holds half a surrogate pair or a control character other than a line break or tab</returns>
    public static string? Text(JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        try
        {
            var text = value.GetString()!;
            return text.Any(character => char.IsControl(character) && character is not ('\n' or '\r' or '\t')) ? null : text;
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }

    private static string Escaped(char character) => string.Format(CultureInfo.InvariantCulture, EscapeFormat, (int)character);

    [GeneratedRegex(@"[\uD800-\uDBFF](?![\uDC00-\uDFFF])|(?<![\uD800-\uDBFF])[\uDC00-\uDFFF]")]
    private static partial Regex LoneSurrogate();
}
