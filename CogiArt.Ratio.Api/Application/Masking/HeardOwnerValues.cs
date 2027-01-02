// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using CogiArt.Common.Api.AboutMe;
using CogiArt.Common.Api.Llm.Masking;
using CogiArt.Ratio.Api.Application.AboutMe;
using CogiArt.Ratio.Api.Application.Orchestration;

namespace CogiArt.Ratio.Api.Application.Masking;

/// <summary>
/// The name and the postal code the owner said in a conversation, read by code alone and never from pasted text. It is generous where
/// <see cref="AboutMePrefillReader"/> is strict: every name a message may give counts, also one taken back later, because here a word
/// too many costs nothing and the owner still sees the real one.
/// </summary>
internal static partial class HeardOwnerValues
{
    private const string OwnName = "Ratio";

    /// <param name="messages">The messages of one conversation, oldest first</param>
    internal static IEnumerable<LlmMaskValue> Read(IReadOnlyList<RunMessageView> messages)
    {
        for (var index = 0; index < messages.Count; index++)
        {
            var speech = AboutMePrefillReader.Speech(messages[index]);
            if (speech.Length == 0)
            {
                continue;
            }

            var asked = AboutMePrefillReader.AskedBefore(messages, index)?.Kind;
            foreach (var name in asked == AboutMeKind.CallName ? NamesInAnswer(speech) : Introduced(speech))
            {
                yield return new LlmMaskValue(LlmMaskKind.Name, name);
            }

            if (asked == AboutMeKind.HomeTown)
            {
                foreach (var code in PostalCodes(speech))
                {
                    yield return new LlmMaskValue(LlmMaskKind.Address, code);
                }
            }
        }
    }

    /// <summary>Every name in a sentence that answers the question for the name.</summary>
    /// <param name="speech">The owner's own words</param>
    internal static IEnumerable<string> NamesInAnswer(string speech) =>
        Introduced(speech)
            .Concat(Am().Matches(speech).SelectMany(match => Names(match.Groups["name"].Value, AboutMePrefillReader.IsNoName)))
            .Concat(ClauseEnd().Split(speech).Select(part => Filler().Replace(part, string.Empty)).Where(part => WholeName().IsMatch(part)).SelectMany(part => Names(part, AboutMePrefillReader.IsNoName)))
            .Distinct(StringComparer.Ordinal);

    private static IEnumerable<string> Introduced(string speech) =>
        Introduction().Matches(speech).SelectMany(match => Names(match.Groups["name"].Value, AboutMePrefillReader.IsNeverName));

    private static IEnumerable<string> Names(string said, Func<string, bool> isNoName)
    {
        var words = said.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .SkipWhile(isNoName)
            .TakeWhile(word => !isNoName(word))
            .ToList();
        var name = string.Join(' ', words);
        return name.Length == 0 || string.Equals(name, OwnName, StringComparison.OrdinalIgnoreCase) ? [] : [name];
    }

    // In figures, and in words as they were said, with the figures they mean: an answer may hold either.
    private static IEnumerable<string> PostalCodes(string speech)
    {
        foreach (Match figures in Figures().Matches(speech))
        {
            yield return figures.Value;
        }

        var said = new List<Match>();
        foreach (Match word in Word().Matches(speech))
        {
            var isNumber = AboutMeNumberWords.Value(word.Value) is not null;
            var goesOn = said.Count > 0 && string.IsNullOrWhiteSpace(speech[(said[^1].Index + said[^1].Length)..word.Index]);
            if (isNumber && (said.Count == 0 || goesOn))
            {
                said.Add(word);
                continue;
            }

            foreach (var value in Spoken(speech, said))
            {
                yield return value;
            }

            said = isNumber ? [word] : [];
        }

        foreach (var value in Spoken(speech, said))
        {
            yield return value;
        }
    }

    private static IEnumerable<string> Spoken(string speech, List<Match> said) =>
        said.Count > 0 && AboutMeNumberWords.PostalCode([.. said.Select(word => word.Value)]) is { } code
            ? [speech[said[0].Index..(said[^1].Index + said[^1].Length)], code]
            : [];

    private const string NameWord = @"\p{Lu}[\p{L}'’\-]+";
    private const string FullName = NameWord + @"(?:[ ]+(?:(?:von|vom|van|der|den|de|du|del|della|di|da|la|le|zu)[ ]+){0,2}" + NameWord + "){0,3}";

    [GeneratedRegex(
        @"(?i:\b(?:ich hei(?:ss|ß)e|man nennt mich|(?:mein|der|my) (?:vor|nach|ruf|familien)?name (?:ist|is|wäre)|my name is|my name's|nennt? mich|nennen sie mich|nennen mich"
        + @"|call me|je m['’]appelle|mon (?:pré)?nom est|appelle[sz]?[- ]moi|appelez[- ]moi|mi chiamo|il mio nome è|chiamami|mi chiami|mi chiamano)"
        + @"(?:[ ]+(?:bitte|einfach|doch|gern|gerne|lieber|nur|auch|alle|please|just|simply|simplement|plutôt|pure|semplicemente))*)[ ]*[:,]?[ ]+[«»""“„]?(?<name>" + FullName + ")")]
    private static partial Regex Introduction();

    [GeneratedRegex(@"(?i:\b(?:ich bin|i am|i['’]m|je suis|c['’]est|sono)(?:[ ]+(?:der|die|einfach|la|le))?)[ ]+(?<name>" + FullName + ")")]
    private static partial Regex Am();

    [GeneratedRegex(@"[.!?;,:\n()«»""“”„]+|\s[-–—]\s|\s(?:oder|und|aber|or|and|but|ou|et|mais|o|e|ma)\s", RegexOptions.IgnoreCase)]
    private static partial Regex ClauseEnd();

    [GeneratedRegex(@"^\s*(?:(?:einfach|nur|bitte|am liebsten|lieber|gern|gerne|sag|also|ja|nein|nee|hallo|just|please|yes|no|simplement|oui|non|sì|semplicemente)\b\s*)+|\s+(?:bitte|einfach|reicht|genügt|ist recht|ist gut|passt|please|is fine|suffit|va bene|basta)\s*$|^\s+|\s+$", RegexOptions.IgnoreCase)]
    private static partial Regex Filler();

    [GeneratedRegex("^" + FullName + "$")]
    private static partial Regex WholeName();

    // A year behind «seit» is no postal code.
    [GeneratedRegex(@"(?<!\b(?:seit|ab|jahr|since|year|depuis|année|dal|anno)\s+)(?<![\d.,'’])\d{4,5}(?![\d'’]|[.,]\d)", RegexOptions.IgnoreCase)]
    private static partial Regex Figures();

    [GeneratedRegex(@"\p{L}+")]
    private static partial Regex Word();
}
