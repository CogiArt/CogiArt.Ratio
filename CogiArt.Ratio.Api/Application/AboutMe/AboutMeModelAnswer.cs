// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using System.Text.RegularExpressions;
using CogiArt.Common.Api.AboutMe;

namespace CogiArt.Ratio.Api.Application.AboutMe;

/// <summary>
/// Reads the model's answer strictly: one JSON object with exactly the ten fields, else nothing of it counts. Each value is checked
/// alone and dropped when it is no choice of the card, no postal code of four or five digits, too long, or a name, town or country
/// the owner never said. Occupation, pastimes, subjects and work place are lists divided by commas: each part must stand in the
/// owner's words as whole words, else the field is dropped; a subject that repeats a pastime drops the subjects.
/// </summary>
public static partial class AboutMeModelAnswer
{
    private const string CallNameKey = "callName";
    private const string AddressFormKey = "addressForm";
    private const string GenderKey = "gender";
    private const string PostalCodeKey = "postalCode";
    private const string HomeTownKey = "homeTown";
    private const string CountryKey = "country";
    private const string OccupationKey = "occupation";
    private const string HobbyKey = "hobby";
    private const string InterestKey = "interest";
    private const string WorkPlaceKey = "workPlace";
    private const char PartSeparator = ',';
    private const string PartJoin = ", ";
    private const char FullStop = '.';
    private const string WordStart = @"(?<![\p{L}\p{N}])";
    private const string WordEnd = @"(?![\p{L}\p{N}])";
    private const string Fence = "```";
    private static readonly string[] Keys =
        [CallNameKey, AddressFormKey, GenderKey, PostalCodeKey, HomeTownKey, CountryKey, OccupationKey, HobbyKey, InterestKey, WorkPlaceKey];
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
            string? InTheirWords(string key, AboutMeKind kind) => Value(key) is { } value ? Listed(value, said, AboutMeKinds.MaxLength(kind)) : null;
            var hobby = InTheirWords(HobbyKey, AboutMeKind.Hobby);
            var interest = InTheirWords(InterestKey, AboutMeKind.Interest);

            return new AboutMePrefill(
                Said(CallNameKey, AboutMeKind.CallName),
                Choice(AddressFormKey, AddressForms),
                Choice(GenderKey, Genders),
                Value(PostalCodeKey) is { } code && PostalCode().IsMatch(code) ? code : null,
                Said(HomeTownKey, AboutMeKind.HomeTown),
                Said(CountryKey, AboutMeKind.Country),
                InTheirWords(OccupationKey, AboutMeKind.Occupation),
                hobby,
                Repeats(hobby, interest) ? null : interest,
                InTheirWords(WorkPlaceKey, AboutMeKind.WorkPlace));
        }
        catch (JsonException)
        {
            return AboutMePrefill.Empty;
        }
    }

    private static string? Listed(string value, string said, int maxLength)
    {
        var parts = Parts(value);
        var joined = string.Join(PartJoin, parts);
        return parts.Length > 0 && joined.Length <= maxLength && !NoName().IsMatch(joined)
            && parts.All(part => Regex.IsMatch(said, WordStart + Regex.Escape(part) + WordEnd, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
            ? joined
            : null;
    }

    private static string[] Parts(string value) => value.Split(PartSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .Select(part => part.TrimEnd(FullStop)).Where(part => part.Length > 0).ToArray();

    private static bool Repeats(string? pastimes, string? subjects) =>
        pastimes is not null && subjects is not null && Parts(pastimes).Intersect(Parts(subjects), StringComparer.OrdinalIgnoreCase).Any();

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
