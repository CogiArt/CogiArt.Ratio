// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using System.Text.RegularExpressions;
using CogiArt.Common.Api.AboutMe;

namespace CogiArt.Ratio.Api.Application.AboutMe;

/// <summary>
/// Reads the model's answer strictly: one JSON object with no key but the ten fields and none twice, else nothing of it counts; a
/// key left out counts as null. Each value is checked
/// alone and dropped when it is no choice of the card, no postal code of four or five digits, too long, or a name, town or country
/// the owner never said. Occupation, pastimes, subjects and work place are lists divided by commas: a part that does not stand in the
/// owner's words as whole words, holds a digit or no longer fits the field is dropped alone, and so is a subject that repeats a pastime. Only an earlier
/// occupation beside another one may carry a word for «earlier» in front that the owner did not say there; alone it loses that word. Several work places are joined by a slash, since the house takes no comma in a place.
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
    private const string PlaceJoin = " / ";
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
            if (root.ValueKind != JsonValueKind.Object || root.EnumerateObject().Any(field => !Keys.Contains(field.Name)))
            {
                return AboutMePrefill.Empty;
            }

            string? Value(string key) =>
                root.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString()!.Trim() : null;
            string? Choice(string key, string[] choices) => Value(key) is { } value && choices.Contains(value) ? value : null;
            string? Said(string key, AboutMeKind kind) =>
                Value(key) is { Length: > 0 } value && value.Length <= AboutMeKinds.MaxLength(kind) && !NoName().IsMatch(value)
                && said.Contains(value, StringComparison.OrdinalIgnoreCase) ? value : null;
            string? InTheirWords(string key, AboutMeKind kind, string join = PartJoin, bool mayBeEarlier = false) =>
                Value(key) is { } value ? Listed(value, said, AboutMeKinds.MaxLength(kind), join, mayBeEarlier) : null;
            var hobby = InTheirWords(HobbyKey, AboutMeKind.Hobby);
            var interest = InTheirWords(InterestKey, AboutMeKind.Interest);

            return new AboutMePrefill(
                Said(CallNameKey, AboutMeKind.CallName),
                Choice(AddressFormKey, AddressForms),
                Choice(GenderKey, Genders),
                Value(PostalCodeKey) is { } code && PostalCode().IsMatch(code) ? code : null,
                Said(HomeTownKey, AboutMeKind.HomeTown),
                Said(CountryKey, AboutMeKind.Country),
                InTheirWords(OccupationKey, AboutMeKind.Occupation, mayBeEarlier: true),
                hobby,
                Without(interest, hobby),
                InTheirWords(WorkPlaceKey, AboutMeKind.WorkPlace, PlaceJoin));
        }
        catch (JsonException)
        {
            return AboutMePrefill.Empty;
        }
    }

    private static string? Listed(string value, string said, int maxLength, string join, bool mayBeEarlier)
    {
        var kept = string.Empty;
        var parts = Parts(value);
        var beside = mayBeEarlier && parts.Any(part => !EarlierWord().IsMatch(part) && Stands(said, part));
        foreach (var given in parts)
        {
            var bare = mayBeEarlier ? EarlierWord().Replace(given, string.Empty) : given;
            var part = beside || Stands(said, given) ? given : bare;
            var joined = kept.Length == 0 ? part : kept + join + part;
            if (joined.Length <= maxLength && !NoName().IsMatch(part)
                && (Stands(said, part) || Stands(said, bare)))
            {
                kept = joined;
            }
        }

        return kept.Length > 0 ? kept : null;
    }

    private static bool Stands(string said, string part) =>
        Regex.IsMatch(said, WordStart + Regex.Escape(part) + WordEnd, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static string[] Parts(string value) => value.Split(PartSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .Select(part => part.TrimEnd(FullStop)).Where(part => part.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();

    private static string? Without(string? subjects, string? pastimes)
    {
        if (subjects is null || pastimes is null)
        {
            return subjects;
        }

        var left = string.Join(PartJoin, Parts(subjects).Where(part => !Parts(pastimes).Contains(part, StringComparer.OrdinalIgnoreCase)));
        return left.Length > 0 ? left : null;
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

    [GeneratedRegex(@"^(?:früher|formerly|autrefois|in passato)\s+(?=\S)", RegexOptions.IgnoreCase)]
    private static partial Regex EarlierWord();

    [GeneratedRegex(@"\A[0-9]{4,5}\z")]
    private static partial Regex PostalCode();
}
