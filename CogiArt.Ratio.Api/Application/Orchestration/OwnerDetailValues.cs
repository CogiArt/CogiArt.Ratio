// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using System.Text.RegularExpressions;
using CogiArt.Common.Api.AboutMe;

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// The owner's details that do not leave for another party without a click (town, work place, whole call name), and whether one of them
/// stands as a whole word in a call's input, at any depth and whatever its case.
/// </summary>
public static class OwnerDetailValues
{
    private static readonly AboutMeKind[] HeldBack = [AboutMeKind.HomeTown, AboutMeKind.WorkPlace, AboutMeKind.CallName];

    public static IReadOnlyList<string> Of(AboutMeDetails details) =>
        HeldBack.SelectMany(details.AllOf).Select(value => value.Trim()).Where(value => value.Length > 0).ToList();

    public static bool StandIn(object parameters, IReadOnlyList<string> values) =>
        values.Count > 0 && Holds(JsonSerializer.SerializeToElement(parameters), values);

    private static bool Holds(JsonElement element, IReadOnlyList<string> values) => element.ValueKind switch
    {
        JsonValueKind.Object => element.EnumerateObject().Any(property => Holds(property.Value, values)),
        JsonValueKind.Array => element.EnumerateArray().Any(item => Holds(item, values)),
        JsonValueKind.String => values.Any(value => Regex.IsMatch(
            element.GetString()!, $@"(?<![\p{{L}}\p{{N}}]){Regex.Escape(value)}(?![\p{{L}}\p{{N}}])",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)),
        _ => false,
    };
}
