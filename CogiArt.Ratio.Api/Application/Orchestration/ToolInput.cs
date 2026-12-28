// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// Says whether a tool takes no input at all, by the same strict reading as the library's: its schema is an object without properties that
/// allows no others. A schema with any other keyword, a doubled one, or one that cannot be read counts as taking input.
/// </summary>
public static class ToolInput
{
    private const string TypeKey = "type";
    private const string ObjectType = "object";
    private const string PropertiesKey = "properties";
    private const string RequiredKey = "required";
    private const string AdditionalPropertiesKey = "additionalProperties";

    /// <param name="inputSchema">The JSON schema the owner accepted for the tool</param>
    public static bool TakesNone(JsonElement inputSchema)
    {
        if (inputSchema.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        var keywords = inputSchema.EnumerateObject().ToList();
        return keywords.All(SaysNothingIsTaken)
            && keywords.DistinctBy(keyword => keyword.Name).Count() == keywords.Count
            && keywords.Any(keyword => keyword.NameEquals(TypeKey))
            && keywords.Any(keyword => keyword.NameEquals(AdditionalPropertiesKey));
    }

    private static bool SaysNothingIsTaken(JsonProperty keyword) => keyword.Name switch
    {
        TypeKey => keyword.Value.ValueKind == JsonValueKind.String && keyword.Value.ValueEquals(ObjectType),
        PropertiesKey => keyword.Value.ValueKind == JsonValueKind.Object && !keyword.Value.EnumerateObject().Any(),
        RequiredKey => keyword.Value.ValueKind == JsonValueKind.Array && keyword.Value.GetArrayLength() == 0,
        AdditionalPropertiesKey => keyword.Value.ValueKind == JsonValueKind.False,
        _ => false,
    };
}
