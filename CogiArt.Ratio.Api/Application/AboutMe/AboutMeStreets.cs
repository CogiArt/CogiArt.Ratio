// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.RegularExpressions;
using CogiArt.Common.Api.AboutMe;
using CogiArt.Ratio.Api.Application.Orchestration;

namespace CogiArt.Ratio.Api.Application.AboutMe;

/// <summary>
/// The owner's own street and house number, read by code alone from the answer to the question about the home or from a sentence that says
/// that they live there; no model is asked for it. It counts only when the rest of its sentence is a place or nothing; with a postal code
/// in words that cannot be read, only beside the very town of that sentence. Rather empty than
/// wrong: any other street the person names later, wherever it stands in their words, another house number or a word against it empties it; only a sentence about work that says nothing of a home does not count. House numbers in words are read in German, else in digits.
/// </summary>
internal sealed partial class AboutMeStreets
{
    // The library's length of that field, which Ratio's own code never names.
    private const int MaxLength = 120;

    private string? _street;
    private string? _town;
    private bool _onlyWithTown;
    private bool _disputed;

    /// <summary>Whether the owner named a street of their own, read or not: what the card says when it gets none.</summary>
    public bool Named { get; private set; }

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
                _disputed |= Against(speech, next) || NamesOtherStreet(_street, speech);
                next = false;
            }

            var before = _street;
            var asked = AboutMePrefillReader.AskedBefore(messages, index)?.Kind == AboutMeKind.HomeTown;
            foreach (var sentence in AboutMePrefillReader.Sentences(speech))
            {
                if (_street is not null && IsAboutWorkAlone(sentence))
                {
                    continue;
                }

                Named |= !IsAboutWorkAlone(sentence) && (asked || LivesThere().IsMatch(sentence)) && NamesStreet(sentence);
                _disputed |= _street is not null && NamesOtherNumber(_street, sentence, direct);
                Read(sentence, asked);
            }

            if (before is null && _street is not null)
            {
                next = true;
                var name = _street[.._street.LastIndexOf(' ')];
                _disputed |= NamesOtherStreet(_street, speech[speech.IndexOf(name, StringComparison.Ordinal)..]);
            }
        }
    }

    /// <summary>The street that goes with the town suggested in the end, or null.</summary>
    /// <param name="town">That town, or null</param>
    /// <param name="townInDoubt">The conversation names more than one town, or takes one back</param>
    public string? Beside(string? town, bool townInDoubt) =>
        !_disputed && !townInDoubt && _street?.Length <= MaxLength
        && ((!_onlyWithTown && (town is null || _town is null)) || string.Equals(town, _town, StringComparison.OrdinalIgnoreCase)) ? _street : null;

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

        rest = BeforePlace().Replace(rest, string.Empty);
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
        var unread = UnreadPostalCode().Match(home.Place);
        if (home.Place.Length > 0 && !AboutMePrefillReader.Place(home.Place[unread.Length..], place))
        {
            return;
        }

        var town = place.HomeTown.FirstOrDefault();
        if (unread.Success && town is null)
        {
            return;
        }

        if (_street is not null)
        {
            _disputed |= !string.Equals(_street, home.Street, StringComparison.OrdinalIgnoreCase)
                || (_town is not null && town is not null && !string.Equals(_town, town, StringComparison.OrdinalIgnoreCase));
            _town ??= town;
        }
        else if (asked || home.Own)
        {
            (_street, _town, _onlyWithTown) = (home.Street, town, unread.Success);
        }
    }

    // «Die Hausnummer ist 21.» or, right after the address, «21» alone: another one than the one read, also without a «no».
    private static bool NamesOtherNumber(string street, string sentence, bool direct) =>
        (NumberWord().IsMatch(sentence) || (direct && OnlyNumber().IsMatch(sentence))) && NumbersIn(sentence).Any(number => !IsNumberOf(street, number));

    // No sentence pattern on purpose: whatever is said about the other street, the one read is in doubt, unless it is plainly the work place.
    private static bool NamesOtherStreet(string street, string speech)
    {
        var name = Plain(street[..street.LastIndexOf(' ')]);
        speech = string.Join('\n', AboutMePrefillReader.Parts(speech).Where(part => !IsAboutWorkAlone(part)));
        return AnyStreet().Matches(speech).Concat(Street().Matches(speech)).Any(said =>
            !$" {name}".EndsWith($" {Plain(said.Value.Trim())}", StringComparison.OrdinalIgnoreCase)
            || NumberAfter(speech[(said.Index + said.Length)..]) is { } number && !IsNumberOf(street, number))
            || AboutMePrefillReader.Parts(speech).Any(part => HomeWord().IsMatch(part) && NamesOtherPlaceWithNumber(street, name, part));
    }

    // «Im Grund 4», «Bachtelen 3»: an address without a word for a street, so only in a sentence about the home. A postal code is no house number.
    private static bool NamesOtherPlaceWithNumber(string street, string name, string sentence) =>
        PlaceWord().Matches(sentence).Any(word => NumberAfter(sentence[(word.Index + word.Length)..]) is { } number
            && (!IsNumberOf(street, number) || !$" {name}".EndsWith($" {Plain(word.Value)}", StringComparison.OrdinalIgnoreCase)));

    private static bool NamesStreet(string sentence) => AnyStreet().IsMatch(sentence) || Street().IsMatch(sentence)
        || PlaceWord().Matches(sentence).Any(word => NumberAfter(sentence[(word.Index + word.Length)..]) is not null);

    private static bool IsAboutWorkAlone(string sentence) => WorkWord().IsMatch(sentence) && !HomeWord().IsMatch(sentence);

    // Read as Split reads it, or the address itself would count as another one.
    private static string? NumberAfter(string rest)
    {
        if (HouseNumber().Match(rest) is { Success: true } digits)
        {
            return digits.Groups["number"].Value + digits.Groups["letter"].Value;
        }

        var (words, left) = Numbers(rest);
        var house = words.Count == 0 || AboutMeNumberWords.PostalCode(words) is not null ? null : AboutMeNumberWords.Divide(words)?.House ?? AboutMeNumberWords.Value(words[0]);
        return house is null ? null : house.Value.ToString(CultureInfo.InvariantCulture) + Letter().Match(left).Groups["letter"].Value;
    }

    private static bool IsNumberOf(string street, string number) =>
        string.Equals(street[(street.LastIndexOf(' ') + 1)..], number, StringComparison.OrdinalIgnoreCase);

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

    private const string Adjective = @"(?:(?:Alte[rs]?|Neue[rs]?|Obere[rs]?|Untere[rs]?|Grosse[rs]?|Kleine[rs]?|Hintere[rs]?|Vordere[rs]?)\s+)";
    private const string Romance = @"(?:Rue|Avenue|Route|Chemin|Place|Via|Viale|Piazza|Corso)(?:\s+(?:de la|de|du|des|della|delle|dei|del|di))?(?:\s+\p{Lu}" + Letters + "){1,3}";

    // No capitalised word may stand right before it: «Muster Strasse» and «Am Musterweg» leave open where the name begins.
    // But for a preposition the sentence begins with.
    [GeneratedRegex(@"(?:(?<=^(?:In|An|Am|Im)\s)|(?<![\p{L}\p{N}\-]|\p{Lu}[\p{L}'’\-]*\s))(?:(?:(?<=(?i:adresse (?:ist|lautet)):?\s)(?:Im|Am|An der|An den|Auf der|In der|Zum|Zur)\s+\p{Lu}" + Letters
        + @")|(?:(?:Alte[rs]?|Neue[rs]?|Obere[rs]?|Untere[rs]?|Grosse[rs]?|Kleine[rs]?|Hintere[rs]?|Vordere[rs]?)\s+)?\p{Lu}[\p{L}'’\-]*" + Suffix
        + @"|" + Romance + @")(?=\s)")]
    private static partial Regex Street();

    [GeneratedRegex(@"^\s+(?<number>[1-9]\d{0,2})(?:\s?(?<letter>[a-zA-Z]))?(?![\p{L}\p{N}/\-–])")]
    private static partial Regex HouseNumber();

    [GeneratedRegex(@"^\s+(?<letter>[a-zA-Z])(?!\p{L})")]
    private static partial Regex Letter();

    [GeneratedRegex(@"^[\s,]*in\s+(?!der\b|the\b)", RegexOptions.IgnoreCase)]
    private static partial Regex BeforePlace();

    [GeneratedRegex(@"^\s*(?<word>\p{L}+)(?<comma>\s*,)?(?![\p{L}\p{N}/\-–])")]
    private static partial Regex LeadingWord();

    [GeneratedRegex(@"\b(?:haus)?(?:nummer|nr)\b", RegexOptions.IgnoreCase)]
    private static partial Regex NumberWord();

    [GeneratedRegex(@"^\s*(?:(?:es|das) ist\s+)?(?:die\s+)?(?:\d{1,3}(?:\s?[a-z])?|\p{L}+)\s*$", RegexOptions.IgnoreCase)]
    private static partial Regex OnlyNumber();

    [GeneratedRegex(@"(?<![\p{L}\p{N}])\d+(?:\s?[a-zA-Z](?!\p{L}))?")]
    private static partial Regex Digits();

    // Wherever it stands; an article before «Strasse» names none.
    [GeneratedRegex(@"(?<![\p{L}\p{N}\-])(?:" + Adjective + @"?\p{Lu}[\p{L}'’\-]*" + Suffix + @"|(?!(?:Die|Der|Das|Diese|Eine|Meine|Deine|Unsere|Ihre|Welche)\s)\p{Lu}"
        + Letters + @"\s+" + Suffix + "|" + Romance + @")(?![\p{L}\p{N}])")]
    private static partial Regex AnyStreet();

    [GeneratedRegex(@"\b(?:arbeit(?!s?los)\w*|büro\w*|firm(?:a|en)\w*|werkst[aä]tt\w*|work(?:s|ed|ing|place|shop)?|office|company|travail\w*|bureau\w*|entreprise|atelier|lavor\w*|ufficio|ditta|azienda|officina)\b", RegexOptions.IgnoreCase)]
    private static partial Regex WorkWord();

    // Without a word boundary in front where a compound says it too: «Privatadresse», «Homeoffice».
    [GeneratedRegex(@"wohn|adress|address|indirizzo|daheim|zuhause|home|(?<!schul|kranken)haus\b|hause\b|domicil|\b(?:leb(?:e|en|st|t|te)|zieh\w*|zog\w*|\w*gezogen|umzug\w*|umzieh\w*|liv(?:e|es|ed|ing)|mov(?:e|es|ed|ing)|resid\w*|habit\w*|viv\w*|vis|vit|logement|maison|chez moi|d[ée]m[ée]nag\w*|emm[ée]nag\w*|abit\w*|casa|trasfer\w*|traslo\w*)\b", RegexOptions.IgnoreCase)]
    private static partial Regex HomeWord();

    // Who lives there and «Hausnummer» are no place.
    [GeneratedRegex(@"(?<![\p{L}\p{N}])(?!(?:Ich|Wir|Sie|Die|Alle|Seit|Hausnummer|Nummer|Nr)(?!\p{L}))\p{Lu}[\p{L}'’\-]+(?![\p{L}\p{N}])")]
    private static partial Regex PlaceWord();

    [GeneratedRegex(@"\p{L}+")]
    private static partial Regex Word();

    [GeneratedRegex(@"^\s*(?:ich (?:wohne|lebe)\b(?:\s+(?:jetzt|heute|hier|derzeit|aktuell)\b)*|meine adresse (?:ist|lautet)\b:?)\s*", RegexOptions.IgnoreCase)]
    private static partial Regex LivesThere();

    [GeneratedRegex(@"(?<!\p{L})(?:an der|am|an|in der|in|auf der|im)\s*$", RegexOptions.IgnoreCase)]
    private static partial Regex Preposition();

    // One word of at least a thousand. What starts with the thousand or a hundred may go on with the number before it.
    [GeneratedRegex(@"^(?!tausen|hundert)\p{Ll}+tausen\p{Ll}*\s+(?=\p{Lu})")]
    private static partial Regex UnreadPostalCode();

    [GeneratedRegex(@"^\W*falsch\b|\b(?:umgezogen|gezogen|ich meinte|stimmt nicht|(?:ist|war) falsch|korrektur)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Objection();

    [GeneratedRegex(@"^\W*(?:nein|nee|nei|doch nicht)\b", RegexOptions.IgnoreCase)]
    private static partial Regex StartsWithNo();

    [GeneratedRegex(@"\b(?:nicht|nie|kein\w*|nein|nee|nei|doch|sondern|eigentlich|vielmehr|ich meine)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Denial();

    [GeneratedRegex(@"\d|(?:strasse|straße|str\.|weg|gasse|platz|nummer|adresse)\b", RegexOptions.IgnoreCase)]
    private static partial Regex AddressWord();
}
