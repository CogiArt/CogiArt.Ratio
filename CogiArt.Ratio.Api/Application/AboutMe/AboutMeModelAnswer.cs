// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using System.Text.RegularExpressions;
using CogiArt.Common.Api.AboutMe;

namespace CogiArt.Ratio.Api.Application.AboutMe;

/// <summary>
/// Reads the model's answer strictly: one JSON object with exactly the six fields, else nothing of it counts. Each value is checked
/// alone and dropped when it is no choice of the card, no postal code of four or five digits, too long, or a name, town or country
/// the owner never said.
/// </summary>
public static partial class AboutMeModelAnswer
{
    private const string CallNameKey = "callName";
    private const string AddressFormKey = "addressForm";
    private const string GenderKey = "gender";
    private const string PostalCodeKey = "postalCode";
    private const string HomeTownKey = "homeTown";
    private const string CountryKey = "country";
    private const string Fence = "```";
    private static readonly string[] Keys = [CallNameKey, AddressFormKey, GenderKey, PostalCodeKey, HomeTownKey, CountryKey];
    private static readonly string[] AddressForms = [AboutMePrefillReader.Informal, AboutMePrefillReader.Formal];
    private static readonly string[] Genders = [AboutMePrefillReader.Female, AboutMePrefillReader.Male, AboutMePrefillReader.Diverse];
    private static readonly JsonDocumentOptions Strict = new() { AllowDuplicateProperties = false };

    /// <param name="content">The model's answer</param>
    /// <param name="said">The owner's words the model was given</param>
    public static AboutMePrefill Read(string? content, string said)
    {
        try
        {
            using var document = JsonDocument.Parse(Unfenced(content ?? string.Empty), Strict);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object || !root.EnumerateObject().Select(field => field.Name).Order().SequenceEqual(Keys.Order()))
            {
                return AboutMePrefill.Empty;
            }

            string? Value(string key) => root.GetProperty(key) is { ValueKind: JsonValueKind.String } value ? value.GetString()!.Trim() : null;
            string? Choice(string key, string[] choices) => Value(key) is { } value && choices.Contains(value) ? value : null;
            string? Said(string key, AboutMeKind kind) =>
                Value(key) is { Length: > 0 } value && value.Length <= AboutMeKinds.MaxLength(kind) && !NoName().IsMatch(value)
                && said.Contains(value, StringComparison.OrdinalIgnoreCase) ? value : null;

            return new AboutMePrefill(
                Said(CallNameKey, AboutMeKind.CallName),
                Choice(AddressFormKey, AddressForms),
                Choice(GenderKey, Genders),
                Value(PostalCodeKey) is { } code && PostalCode().IsMatch(code) ? code : null,
                Said(HomeTownKey, AboutMeKind.HomeTown),
                Said(CountryKey, AboutMeKind.Country));
        }
        catch (JsonException)
        {
            return AboutMePrefill.Empty;
        }
    }

    private static string Unfenced(string content)
    {
        var text = content.Trim();
        return text.StartsWith(Fence, StringComparison.Ordinal) && text.EndsWith(Fence, StringComparison.Ordinal) && text.IndexOf('\n') is > 0 and var line
            && line < text.Length - Fence.Length
            ? text[line..^Fence.Length]
            : text;
    }

    [GeneratedRegex(@"[\p{Nd}\p{C}]")]
    private static partial Regex NoName();

    [GeneratedRegex(@"\A[0-9]{4,5}\z")]
    private static partial Regex PostalCode();
}
