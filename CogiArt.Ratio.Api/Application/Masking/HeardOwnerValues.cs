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
/// too many costs nothing and the owner still sees the real one. A title is never part of a name, and «I am …» without the question
/// counts only behind a greeting or a title, because it mostly says a trade or a state.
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
            foreach (var name in asked == AboutMeKind.CallName ? NamesInAnswer(speech) : Introduced(speech).Distinct(StringComparer.Ordinal))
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
    internal static IEnumerable<string> NamesInAnswer(string speech)
    {
        var plain = Title().Replace(speech, string.Empty);
        var parts = ClauseEnd().Split(plain).Select(part => Filler().Replace(part, string.Empty)).ToList();
        return Introduced(speech)
            .Concat(Am().Matches(plain).SelectMany(match => Names(match, IsNoNameOrState)))
            .Concat(parts.Where(part => WholeName().IsMatch(part) && !Am().IsMatch(part)).SelectMany(part => Names(part, IsNoNameOrState)))
            .Concat(parts.Where(part => SmallWord().IsMatch(part) && !IsNoNameOrState(part)).SelectMany(WrittenSmall))
            .Distinct(StringComparer.Ordinal);
    }

    private static IEnumerable<string> Introduced(string speech)
    {
        var plain = Title().Replace(speech, string.Empty);
        return Introduction().Matches(plain).Concat(Called().Matches(plain)).SelectMany(match => Names(match, AboutMePrefillReader.IsNeverName))
            .Concat(AmWithTitle().Matches(speech).Concat(Greeting().Matches(plain)).SelectMany(match => Names(match, IsNoNameOrState)))
            .Concat(SmallIntroduction().Matches(plain).Select(match => match.Groups["name"].Value)
                .Where(name => !name.Split(' ').Any(IsNoNameOrState)).SelectMany(WrittenSmall));
    }

    private static bool IsNoNameOrState(string word) =>
        AboutMePrefillReader.IsNoName(word) || HeardNameWords.States.Contains(word) || HeardNameWords.NeverSmall.Contains(word);

    // As it was written, so the small form is found too; an everyday word counts with a capital only.
    private static IEnumerable<string> WrittenSmall(string name)
    {
        var words = name.Split(' ');
        var capitalised = string.Join(' ', words.Select(word => char.ToUpperInvariant(word[0]) + word[1..]));
        return words.Length == 1 && HeardNameWords.Everyday.Contains(name) ? [capitalised]
            : words.Length == 1 ? [name]
            : [capitalised, name];
    }

    private static IEnumerable<string> Names(Match match, Func<string, bool> isNoName) => Names(match.Groups["name"].Value, isNoName);

    private static IEnumerable<string> Names(string said, Func<string, bool> isNoName)
    {
        var words = said.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .SkipWhile(word => isNoName(word) || WholeTitle().IsMatch(word))
            .TakeWhile(word => !isNoName(word))
            .ToList();
        var name = string.Join(' ', words);
        return name.Length == 0 || string.Equals(name, OwnName, StringComparison.OrdinalIgnoreCase) ? [] : [name];
    }

    // In figures, and in words as they were said, with the figures they mean: an answer may hold either.
    /// <param name="speech">The owner's own words about the place</param>
    internal static IEnumerable<string> PostalCodes(string speech)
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
    private const string Quote = @"[«»""“„]?";

    private const string TitleWords =
        @"(?i:(?:dr|prof|ing|lic|med|dent|vet|phil|iur|jur|rer|nat|oec|theol|habil|dipl|mag|mr|mrs|ms|mme|mlle|sig|dott|dott\.ssa|prof\.ssa|sig\.ra|avv|arch)\b\.?"
        + @"|(?:h\.[ ]?c|m|st)\.|(?:herrn?|frau|fräulein|doktor|professor(?:in)?|miss|sir|doctor|monsieur|madame|mademoiselle|docteur|maître|professeure?|signora?|dottor(?:e|essa)?|professor(?:e|essa))\b)";

    private const string Fillers =
        @"(?i:(?:[ ]+(?:bitte|einfach|doch|gern|gerne|lieber|nur|auch|alle|übrigens|eigentlich|nämlich|halt|eben|mal|ruhig|immer"
        + @"|please|just|simply|actually|by the way|simplement|plutôt|d['’]ailleurs|en fait|aussi|pure|semplicemente|comunque|in realtà|anche)\b,?)*)";

    private const string IntroductionWords =
        @"ich hei(?:ss|ß)e|man nennt mich|(?:mein|der|my) (?:vor|nach|ruf|familien)?name (?:ist|is|wäre)|my name is|my name's|nennt? mich|nennen sie mich|nennen mich"
        + @"|je m['’]appelle|mon (?:pré)?nom est|mi chiamo|il mio nome è|chiamami|mi chiami|mi chiamano|chiamarmi|m['’]appeler";

    private const string AmWords = "ich bin|i am|i['’]m|je suis|c['’]est|sono";

    private const string End = @"(?=[ ]*(?:[.!?;,\n]|$)|[ ]+(?:und|and|et|e)[ ])";

    // «Dr. Peter» without its title; a title nothing follows stays and is no name.
    [GeneratedRegex(@"(?<![\p{L}\p{N}.])(?:" + TitleWords + @"(?:[ ]*[-–][ ]*|[ ]+))+(?=\p{L})")]
    private static partial Regex Title();

    [GeneratedRegex("^" + TitleWords + "$")]
    private static partial Regex WholeTitle();

    [GeneratedRegex(
        @"(?i:\b(?:" + IntroductionWords + @"|call me|i go by|appelle[sz]?[- ]moi|appelez[- ]moi))" + Fillers + "[ ]*[:,]?[ ]+" + Quote + "(?<name>" + FullName + ")")]
    private static partial Regex Introduction();

    // «Du kannst mich X nennen», «Sag X zu mir», «Du darfst X zu mir sagen», «Du kannst X sagen»; «Kannst du X sagen, dass …» is about somebody else.
    [GeneratedRegex(
        @"(?i:\bmich)" + Fillers + "[ ]+" + Quote + "(?<name>" + FullName + ")" + Quote + @"[ ]+(?i:nennen)\b"
        + @"|(?i:\bsag(?:t|en sie)?)" + Fillers + "[ ]+" + Quote + "(?<name>" + FullName + ")" + Quote + @"[ ]+(?i:zu mir)\b"
        + @"|(?<![\p{L}])" + Quote + "(?<name>" + FullName + ")" + Quote + @"[ ]+(?i:zu mir sagen)\b"
        + @"|(?i:\b(?:du (?:kannst|darfst)|ihr (?:könnt|dürft)|sie (?:können|dürfen)))" + Fillers + "[ ]+" + Quote + "(?<name>" + FullName + ")" + Quote + @"[ ]+(?i:sagen)\b(?![ ]*,)"
        + @"|(?i:\b(?:you can|you may|just) say)[ ]+" + Quote + "(?<name>" + FullName + ")" + Quote + @"[ ]+(?i:to me)\b")]
    private static partial Regex Called();

    [GeneratedRegex(@"(?i:\b(?:" + IntroductionWords + "))" + Fillers + @"[ ]*[:,]?[ ]+(?<name>\p{Ll}[\p{L}'’\-]+(?:[ ]+\p{Ll}[\p{L}'’\-]+)?)" + End)]
    private static partial Regex SmallIntroduction();

    [GeneratedRegex(@"^\p{Ll}[\p{L}'’\-]{2,}$")]
    private static partial Regex SmallWord();

    [GeneratedRegex(@"(?i:\b(?:" + AmWords + ")(?:[ ]+(?:der|die|einfach|la|le))?)[ ]+(?<name>" + FullName + ")")]
    private static partial Regex Am();

    [GeneratedRegex(@"(?i:\b(?:" + AmWords + ")(?:[ ]+(?:der|die|il|la|le))?)[ ]+(?:" + TitleWords + "(?:[ ]*[-–][ ]*|[ ]+))+(?<name>" + FullName + ")")]
    private static partial Regex AmWithTitle();

    [GeneratedRegex(
        @"(?i:\b(?:hallo|hi|hoi|hey|hello|grüezi|servus|salü|gr(?:ü|ue)(?:ss|ß) gott|guten (?:tag|morgen|abend)|good (?:morning|evening)|bonjour|salut|bonsoir|buongiorno|buonasera|ciao)"
        + @"(?:[ ]+(?:zusammen|ratio))?[ ]*[,.!:–-]?[ ]*(?:" + AmWords + ")(?:[ ]+(?:der|die|il|la|le))?)[ ]+(?<name>" + FullName + ")")]
    private static partial Regex Greeting();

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
