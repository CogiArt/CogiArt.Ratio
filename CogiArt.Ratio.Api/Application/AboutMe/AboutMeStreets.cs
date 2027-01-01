// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.RegularExpressions;
using CogiArt.Common.Api.AboutMe;
using CogiArt.Ratio.Api.Application.Orchestration;

namespace CogiArt.Ratio.Api.Application.AboutMe;

/// <summary>
/// The owner's own street and house number, read by code alone from the answer to the question about the home or from a sentence that says
/// that they live there; no model is asked for it. It counts only when the rest of its sentence is a place or nothing. Rather empty than
/// wrong: a second street or house number, or a later word against it, empties it. House numbers in words are read in German, else in digits.
/// </summary>
internal sealed partial class AboutMeStreets
{
    // The library's length of that field, which Ratio's own code never names.
    private const int MaxLength = 120;

    private string? _street;
    private string? _town;
    private bool _disputed;

    /// <param name="messages">The messages of the conversation, oldest first</param>
    public AboutMeStreets(IReadOnlyList<RunMessageView> messages)
    {
        var next = false;
        for (var index = 0; index < messages.Count; index++)
        {
            var speech = AboutMePrefillReader.Speech(messages[index]);
            if (speech.Length == 0)
            {
                continue;
            }

            var direct = next;
            if (_street is not null)
            {
                _disputed |= Against(speech, next);
                next = false;
            }

            var before = _street;
            var asked = AboutMePrefillReader.AskedBefore(messages, index)?.Kind == AboutMeKind.HomeTown;
            foreach (var sentence in AboutMePrefillReader.Sentences(speech))
            {
                _disputed |= _street is not null && NamesAnother(_street, sentence, direct);
                Read(sentence, asked);
            }

            next |= before is null && _street is not null;
        }
    }

    /// <summary>The street that goes with the town suggested in the end, or null.</summary>
    /// <param name="town">That town, or null</param>
    /// <param name="townInDoubt">The conversation names more than one town, or takes one back</param>
    public string? Beside(string? town, bool townInDoubt) =>
        !_disputed && !townInDoubt && _street?.Length <= MaxLength
        && (town is null || _town is null || string.Equals(town, _town, StringComparison.OrdinalIgnoreCase)) ? _street : null;

    /// <summary>Takes a sentence with a street and a house number apart, or null. Whether what is left is a place, the caller reads.</summary>
    /// <param name="sentence">One sentence, without its full stop</param>
    public static AboutMeHomeAddress? Split(string sentence)
    {
        var said = AboutMePrefillReader.WithoutYes(sentence);
        var street = Street().Match(said);
        if (!street.Success)
        {
            return null;
        }

        var rest = said[(street.Index + street.Length)..];
        string? number, postalCode = null;
        var digits = HouseNumber().Match(rest);
        if (digits.Success)
        {
            number = digits.Groups["number"].Value + digits.Groups["letter"].Value;
            rest = rest[digits.Length..];
        }
        else
        {
            (var words, rest) = Numbers(rest);
            if (words.Count == 0 || AboutMeNumberWords.Divide(words) is not { } divided)
            {
                return null;
            }

            var letter = Letter().Match(rest);
            number = divided.House.ToString(CultureInfo.InvariantCulture) + letter.Groups["letter"].Value;
            postalCode = divided.PostalCode;
            rest = rest[letter.Length..];
        }

        if (postalCode is null)
        {
            (var words, rest) = Numbers(rest.TrimStart(' ', ','));
            postalCode = AboutMeNumberWords.PostalCode(words);
            if (words.Count > 0 && postalCode is null)
            {
                return null;
            }
        }

        var before = said[..street.Index];
        var own = LivesThere().Match(before);
        before = Preposition().Replace(before[own.Length..], string.Empty).Trim(' ', ',');
        var after = $"{postalCode} {rest.Trim(' ', ',')}".Trim();
        return new AboutMeHomeAddress($"{street.Value.Trim()} {number}", before.Length > 0 && after.Length > 0 ? $"{before}, {after}" : before + after, own.Success);
    }

    private void Read(string sentence, bool asked)
    {
        if (Split(sentence) is not { } home)
        {
            return;
        }

        var place = new AboutMeValues();
        if (home.Place.Length > 0 && !AboutMePrefillReader.Place(home.Place, place))
        {
            return;
        }

        var town = place.HomeTown.FirstOrDefault();
        if (_street is not null)
        {
            _disputed |= !string.Equals(_street, home.Street, StringComparison.OrdinalIgnoreCase)
                || (_town is not null && town is not null && !string.Equals(_town, town, StringComparison.OrdinalIgnoreCase));
            _town ??= town;
        }
        else if (asked || home.Own)
        {
            (_street, _town) = (home.Street, town);
        }
    }

    // «Die Hausnummer ist 21.», «Lindenweg 3» or, right after the address, «21» alone: another one than the one read, also without a «no».
    private static bool NamesAnother(string street, string sentence, bool direct)
    {
        var end = street.LastIndexOf(' ');
        var (name, number) = (street[..end], street[(end + 1)..]);
        if (NumberWord().IsMatch(sentence) || (direct && OnlyNumber().IsMatch(sentence)))
        {
            return NumbersIn(sentence).Any(said => !string.Equals(said, number, StringComparison.OrdinalIgnoreCase));
        }

        var other = StreetAlone().Match(AboutMePrefillReader.WithoutYes(sentence));
        if (!other.Success)
        {
            return false;
        }

        var rest = other.Groups["rest"].Value;
        return (rest.Length == 0 || PlaceFollows().IsMatch(rest) || AboutMeNumberWords.Value(Word().Match(rest).Value) is not null)
            && (!string.Equals(Plain(other.Groups["street"].Value), Plain(name), StringComparison.OrdinalIgnoreCase)
                || NumbersIn(rest).Take(1).Any(said => !string.Equals(said, number, StringComparison.OrdinalIgnoreCase)));
    }

    private static IEnumerable<string> NumbersIn(string text) => Digits().Matches(text).Select(digits => digits.Value.Replace(" ", string.Empty, StringComparison.Ordinal))
        .Concat(Word().Matches(text).Select(word => AboutMeNumberWords.Value(word.Value)).OfType<int>().Select(value => value.ToString(CultureInfo.InvariantCulture)));

    private static string Plain(string street) => street.Replace("ß", "ss", StringComparison.Ordinal);

    // «Nein» right after the address means it; later only beside a number or a word for an address.
    private static bool Against(string speech, bool next) =>
        Objection().IsMatch(speech)
        || (next && StartsWithNo().IsMatch(speech))
        || (Denial().IsMatch(speech) && (AddressWord().IsMatch(speech) || Word().Matches(speech).Any(word => AboutMeNumberWords.Value(word.Value) is not null)));

    // The number words at the start, up to a comma, and what follows them.
    private static (List<string> Words, string Left) Numbers(string text)
    {
        var words = new List<string>();
        while (LeadingWord().Match(text) is { Success: true } word && AboutMeNumberWords.Value(word.Groups["word"].Value) is not null)
        {
            words.Add(word.Groups["word"].Value);
            text = text[word.Length..];
            if (word.Groups["comma"].Success)
            {
                break;
            }
        }

        return (words, text);
    }

    private const string Letters = @"[\p{L}'’\-]+";
    private const string Suffix = @"(?i:strasse|straße|str\.|weg|gasse|gässli|gässchen|platz|allee|rain|halde|ring|ufer|promenade)";

    private const string Romance = @"(?:Rue|Avenue|Route|Chemin|Place|Via|Viale|Piazza|Corso)(?:\s+(?:de la|de|du|des|della|delle|dei|del|di))?(?:\s+\p{Lu}" + Letters + "){1,3}";

    // No capitalised word may stand right before it: «Muster Strasse» and «Am Musterweg» leave open where the name begins.
    [GeneratedRegex(@"(?<![\p{L}\p{N}\-]|\p{Lu}[\p{L}'’\-]*\s)(?:(?:(?<=(?i:adresse (?:ist|lautet)):?\s)(?:Im|Am|An der|An den|Auf der|In der|Zum|Zur)\s+\p{Lu}" + Letters
        + @")|(?:(?:Alte[rs]?|Neue[rs]?|Obere[rs]?|Untere[rs]?|Grosse[rs]?|Kleine[rs]?|Hintere[rs]?|Vordere[rs]?)\s+)?\p{Lu}[\p{L}'’\-]*" + Suffix
        + @"|" + Romance + @")(?=\s)")]
    private static partial Regex Street();

    [GeneratedRegex(@"^\s+(?<number>[1-9]\d{0,2})(?:\s?(?<letter>[a-zA-Z]))?(?![\p{L}\p{N}/\-–])")]
    private static partial Regex HouseNumber();

    [GeneratedRegex(@"^\s+(?<letter>[a-zA-Z])(?!\p{L})")]
    private static partial Regex Letter();

    [GeneratedRegex(@"^\s*(?<word>\p{L}+)(?<comma>\s*,)?(?![\p{L}\p{N}/\-–])")]
    private static partial Regex LeadingWord();

    [GeneratedRegex(@"\b(?:haus)?(?:nummer|nr)\b", RegexOptions.IgnoreCase)]
    private static partial Regex NumberWord();

    [GeneratedRegex(@"^\s*(?:(?:es|das) ist\s+)?(?:die\s+)?(?:\d{1,3}(?:\s?[a-z])?|\p{L}+)\s*$", RegexOptions.IgnoreCase)]
    private static partial Regex OnlyNumber();

    [GeneratedRegex(@"(?<![\p{L}\p{N}])\d+(?:\s?[a-zA-Z](?!\p{L}))?")]
    private static partial Regex Digits();

    [GeneratedRegex(@"^\s*(?:(?i:ich (?:wohne|lebe)|jetzt|heute|hier|derzeit|aktuell|neu|also|(?:meine|die) (?:adresse|strasse|straße) (?:ist|lautet|heisst|heißt):?|(?:es|das) ist|ich meine|an der|am|im|in der|auf der|die|der)\s+)*(?<street>(?:\p{Lu}"
        + Letters + @"\s+){0,2}\p{Lu}[\p{L}'’\-]*" + Suffix + @"|\p{Lu}" + Letters + @"\s+" + Suffix + @"|" + Romance + @")(?<rest>(?![\p{L}\p{N}]).*)$")]
    private static partial Regex StreetAlone();

    [GeneratedRegex(@"^\s*(?:,|\d|in\s)", RegexOptions.IgnoreCase)]
    private static partial Regex PlaceFollows();

    [GeneratedRegex(@"\p{L}+")]
    private static partial Regex Word();

    [GeneratedRegex(@"^\s*(?:ich (?:wohne|lebe)\b(?:\s+(?:jetzt|heute|hier|derzeit|aktuell)\b)*|meine adresse (?:ist|lautet)\b:?)\s*", RegexOptions.IgnoreCase)]
    private static partial Regex LivesThere();

    [GeneratedRegex(@"(?<!\p{L})(?:an der|am|in der|auf der|im)\s*$")]
    private static partial Regex Preposition();

    [GeneratedRegex(@"^\W*falsch\b|\b(?:umgezogen|gezogen|ich meinte|stimmt nicht|(?:ist|war) falsch|korrektur)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Objection();

    [GeneratedRegex(@"^\W*(?:nein|nee|nei|doch nicht)\b", RegexOptions.IgnoreCase)]
    private static partial Regex StartsWithNo();

    [GeneratedRegex(@"\b(?:nicht|nie|kein\w*|nein|nee|nei|doch|sondern|eigentlich|vielmehr|ich meine)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Denial();

    [GeneratedRegex(@"\d|(?:strasse|straße|str\.|weg|gasse|platz|nummer|adresse)\b", RegexOptions.IgnoreCase)]
    private static partial Regex AddressWord();
}
