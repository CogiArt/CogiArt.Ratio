// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using CogiArt.Common.Api.AboutMe;
using CogiArt.Ratio.Api.Application.Orchestration;

namespace CogiArt.Ratio.Api.Application.AboutMe;

/// <summary>
/// The owner's first and last name, read by code alone from a sentence that gives exactly two words as the name. Three or more words, a
/// word like «von», a title, another name elsewhere or a later word against it leave both empty. «Ich bin …» counts only as the answer to
/// the question about the name, since it says anything else just as well.
/// </summary>
internal static partial class AboutMeFullName
{
    /// <param name="messages">The messages of the conversation, oldest first</param>
    public static (string? First, string? Last) Read(IReadOnlyList<RunMessageView> messages)
    {
        (string First, string Last)? found = null;
        for (var index = 0; index < messages.Count; index++)
        {
            var asked = AboutMePrefillReader.AskedBefore(messages, index)?.Kind == AboutMeKind.CallName;
            foreach (var part in AboutMePrefillReader.Parts(AboutMePrefillReader.Speech(messages[index])))
            {
                var sentence = AboutMePrefillReader.WithoutYes(part).Trim().TrimEnd('.', '!');
                var said = Introduced().Match(sentence) is { Success: true } introduced ? introduced : asked ? Am().Match(sentence) : Match.Empty;
                if (!said.Success)
                {
                    if (found is { } named && Against().IsMatch(sentence) && Mentions(sentence, named))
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
                if (AboutMePrefillReader.IsNoName(pair.First) || Title().IsMatch(pair.First))
                {
                    continue;
                }

                if (found is { } other && other != pair)
                {
                    return (null, null);
                }

                found = pair;
            }
        }

        return (found?.First, found?.Last);
    }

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

    [GeneratedRegex(@"^(?:Dr|Doktor|Prof|Professor|Frau|Herr|Madame|Monsieur|Signora|Signor)$", RegexOptions.IgnoreCase)]
    private static partial Regex Title();

    [GeneratedRegex(@"\b(?:nicht|nein|falsch|sondern|statt|not|wrong|pas|non|sbagliato)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Against();
}
