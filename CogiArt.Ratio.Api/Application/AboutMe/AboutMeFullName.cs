// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using CogiArt.Common.Api.AboutMe;
using CogiArt.Ratio.Api.Application.Orchestration;

namespace CogiArt.Ratio.Api.Application.AboutMe;

/// <summary>
/// The owner's first and last name, read by code alone from a sentence that gives exactly two words as the name. Three or more words, a
/// word like «von», a title, a common given name in the second place, another name elsewhere or a word against it in the same sentence,
/// right after it or about the name later leave both empty. «Ich bin …» counts only as the answer to
/// the question about the name, since it says anything else just as well.
/// </summary>
internal static partial class AboutMeFullName
{
    /// <param name="messages">The messages of the conversation, oldest first</param>
    public static (string? First, string? Last) Read(IReadOnlyList<RunMessageView> messages)
    {
        (string First, string Last)? found = null;
        var foundAt = -1;
        var reply = -1;
        for (var index = 0; index < messages.Count; index++)
        {
            var speech = AboutMePrefillReader.Speech(messages[index]);
            if (found is not null && reply < 0 && index > foundAt && speech.Length > 0)
            {
                reply = index;
            }

            var asked = AboutMePrefillReader.AskedBefore(messages, index)?.Kind == AboutMeKind.CallName;
            foreach (var part in AboutMePrefillReader.Parts(speech))
            {
                var sentence = AboutMePrefillReader.WithoutYes(part).Trim().TrimEnd('.', '!');
                var said = Introduced().Match(sentence) is { Success: true } introduced ? introduced : asked ? Am().Match(sentence) : Match.Empty;
                if (!said.Success)
                {
                    if (found is { } named && ((index == foundAt || index == reply) && Objection().IsMatch(sentence) || SpeaksAgainst(sentence, named)))
                    {
                        return (null, null);
                    }

                    continue;
                }

                var name = TwoWords().Match(sentence[said.Length..]);
                if (!name.Success)
                {
                    // «Ich heisse Mira» beside «Mira Muster» is the same person; any other name leaves open which one counts.
                    if (found is { } before && !sentence[said.Length..].StartsWith(before.First, StringComparison.OrdinalIgnoreCase))
                    {
                        return (null, null);
                    }

                    continue;
                }

                var pair = (First: name.Groups["first"].Value, Last: name.Groups["last"].Value);
                if (IsNoName(pair.First) || IsNoName(pair.Last) || AboutMeGivenNames.Contains(pair.Last))
                {
                    continue;
                }

                if ((found is { } other && other != pair) || Against().IsMatch(sentence[(said.Length + name.Length)..]))
                {
                    return (null, null);
                }

                if (found is null)
                {
                    (found, foundAt) = (pair, index);
                }
            }
        }

        return (found?.First, found?.Last);
    }

    private static bool IsNoName(string word) => AboutMePrefillReader.IsNoName(word) || Title().IsMatch(word);

    // «Der Nachname ist Meier.» needs no «no»: a word for the name beside another name is one.
    private static bool SpeaksAgainst(string sentence, (string First, string Last) name) =>
        !sentence.EndsWith('?') && (Against().IsMatch(sentence)
            ? Mentions(sentence, name) || NameLabel().IsMatch(sentence)
            : NameLabel().IsMatch(sentence) && !Mentions(sentence, name));

    private static bool Mentions(string sentence, (string First, string Last) name) =>
        sentence.Contains(name.First, StringComparison.OrdinalIgnoreCase) || sentence.Contains(name.Last, StringComparison.OrdinalIgnoreCase);

    private const string NameWord = @"\p{Lu}[\p{L}'’\-]+";

    [GeneratedRegex(@"^(?:nein[\s,]+)?(?:ich hei(?:ss|ß)e|mein name ist|my name is|je m'appelle|mi chiamo)\s+", RegexOptions.IgnoreCase)]
    private static partial Regex Introduced();

    [GeneratedRegex(@"^(?:ich bin|i am|i'm|je suis|sono)\s+", RegexOptions.IgnoreCase)]
    private static partial Regex Am();

    // Nothing may follow but a comma or «und» with a small word: «Mira Muster von Beispiel» and «Mira Muster und Söhne» are no clear pair.
    [GeneratedRegex(@"^(?<first>" + NameWord + @")\s+(?<last>" + NameWord + @")(?=\s*$|\s*,|\s+(?:und|and|et|e)\s+\p{Ll})")]
    private static partial Regex TwoWords();

    [GeneratedRegex(@"^(?:Dr|Doktor|Prof|Professor|Frau|Herr|Fräulein|Tante|Onkel|Oma|Opa|Omi|Opi|Grossmutter|Großmutter|Grossvater|Großvater|Mama|Papa|Schwester|Bruder|Pfarrer|Aunt|Auntie|Uncle|Grandma|Grandpa|Granny|Miss|Mister|Mrs|Mr|Ms|Madame|Mademoiselle|Monsieur|Tata|Tonton|Mamie|Papi|Papy|Signora|Signorina|Signor|Zia|Zio|Nonna|Nonno)$", RegexOptions.IgnoreCase)]
    private static partial Regex Title();

    [GeneratedRegex(@"^\s*(?:nein|nee|falsch|no|non)\b|\b(?:falsch|stimmt nicht|stimmt so nicht|korrektur|ich meinte|sondern|wrong|i meant|faux|sbagliato)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Objection();

    [GeneratedRegex(@"\b(?:(?:vor|nach|familien)?name|(?:first|last|family) name|surname|prénom|nom|cognome|nome)\b", RegexOptions.IgnoreCase)]
    private static partial Regex NameLabel();

    [GeneratedRegex(@"\b(?:nicht|nein|falsch|sondern|statt|korrektur|ich meinte|not|no|wrong|pas|non|faux|sbagliato)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Against();
}
