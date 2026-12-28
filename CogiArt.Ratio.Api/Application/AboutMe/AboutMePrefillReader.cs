// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using CogiArt.Common.Api.AboutMe;
using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Domain.Memory;

namespace CogiArt.Ratio.Api.Application.AboutMe;

/// <summary>
/// Reads the pre-fill for «About me» by code from the owner's own words of one conversation: speech segments only, never pasted text
/// and never a word of Ratio. A field comes from the answer to the fixed question Ratio asked just before, or, where no answer says
/// anything, from the sentence the memory pass assigned to it; in doubt it stays empty. Negations and questions say nothing; two
/// different values leave the field empty.
/// </summary>
public static partial class AboutMePrefillReader
{
    private const string Informal = "informal";
    private const string Formal = "formal";
    private const string Female = "female";
    private const string Male = "male";
    private const string Diverse = "diverse";

    private static readonly HashSet<string> Countries = new(StringComparer.OrdinalIgnoreCase)
    {
        "Schweiz", "Suisse", "Svizzera", "Switzerland", "Liechtenstein", "Deutschland", "Allemagne", "Germania", "Germany", "Österreich",
        "Autriche", "Austria", "Frankreich", "France", "Francia", "Italien", "Italie", "Italia", "Italy", "Luxemburg", "Luxembourg",
        "Belgien", "Niederlande", "Spanien", "Portugal", "England", "Grossbritannien", "USA",
    };

    private static readonly HashSet<string> NoNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "Ja", "Nein", "Gern", "Gerne", "Klar", "Okay", "Ok", "Gut", "Du", "Sie", "Weiter", "Genug", "Hallo", "Danke", "Passt", "Egal", "Später",
    };

    /// <param name="messages">The messages of the conversation, oldest first</param>
    /// <param name="facts">Sentences the memory pass assigned to a field; one counts only when it stands in the owner's speech here</param>
    public static AboutMePrefill Read(IReadOnlyList<RunMessageView> messages, IReadOnlyList<OwnerFactQuote> facts)
    {
        var found = new AboutMeValues();
        var speeches = new List<string>();
        for (var index = 0; index < messages.Count; index++)
        {
            if (messages[index].Role != RunMessageRole.Owner)
            {
                continue;
            }

            var speech = string.Join('\n', messages[index].Segments.Where(segment => segment.Kind == MessageSegmentKind.Speech).Select(segment => segment.Text));
            if (speech.Length == 0)
            {
                continue;
            }

            speeches.Add(speech);
            if (index > 0 && Asked(messages[index - 1]) is { } asked)
            {
                Answer(asked, speech, found);
            }
        }

        var said = Normalized(string.Join('\n', speeches));
        var assigned = new AboutMeValues();
        foreach (var fact in facts.Where(fact => said.Contains(Normalized(fact.Quote), StringComparison.Ordinal)))
        {
            Assigned(fact, assigned);
        }

        return new AboutMePrefill(
            Single(found.CallName, assigned.CallName, AboutMeKind.CallName),
            Single(found.AddressForm, assigned.AddressForm, AboutMeKind.AddressForm),
            Single(found.Gender, assigned.Gender, AboutMeKind.Gender),
            Only(found.PostalCode, assigned.PostalCode),
            Single(found.HomeTown, assigned.HomeTown, AboutMeKind.HomeTown),
            Single(found.Country, assigned.Country, AboutMeKind.Country));
    }

    private static string? Single(HashSet<string> found, HashSet<string> assigned, AboutMeKind kind)
    {
        var value = Only(found, assigned);
        return value?.Length <= AboutMeKinds.MaxLength(kind) ? value : null;
    }

    // The statements and answers come first; the pass's sentences count only where those say nothing.
    private static string? Only(HashSet<string> found, HashSet<string> assigned)
    {
        var values = found.Count > 0 ? found : assigned;
        return values.Count == 1 ? values.First() : null;
    }

    private static AboutMeKind? Asked(RunMessageView previous)
    {
        if (previous.Role != RunMessageRole.Assistant)
        {
            return null;
        }

        var kinds = OnboardingQuestions.All.Where(question => previous.Text.Contains(question.Fragment, StringComparison.Ordinal))
            .Select(question => question.Kind).Distinct().ToList();
        return kinds.Count == 1 ? kinds[0] : null;
    }

    private static IEnumerable<string> Sentences(string speech) =>
        SentenceEnd().Split(speech).Select(part => part.Trim().TrimEnd('.', '!'))
            .Where(part => part.Length > 0 && !part.EndsWith('?') && !Negation().IsMatch(part));

    private static void Answer(AboutMeKind asked, string speech, AboutMeValues found)
    {
        var sentences = Sentences(speech).ToList();
        if (sentences.Count == 0)
        {
            return;
        }

        var first = YesWords().Replace(sentences[0], string.Empty);
        switch (asked)
        {
            case AboutMeKind.CallName:
                if (NickName().Match(speech) is { Success: true } nick)
                {
                    Name(nick.Groups["name"].Value, found);
                }
                else if (OwnName().Match(first) is { Success: true } own && !own.Groups["second"].Success)
                {
                    Name(own.Groups["name"].Value, found);
                }
                else if (OneName().IsMatch(first))
                {
                    Name(first, found);
                }

                break;
            case AboutMeKind.AddressForm:
                var clear = string.Join(' ', sentences);
                if (InformalWord().IsMatch(clear))
                {
                    found.AddressForm.Add(Informal);
                }

                if (FormalWord().IsMatch(clear))
                {
                    found.AddressForm.Add(Formal);
                }

                break;
            case AboutMeKind.Gender:
                Gender(string.Join(' ', sentences), found);
                break;
            case AboutMeKind.HomeTown:
                // A short answer is the place itself; a whole sentence holds it behind its first «in».
                if (!Place(first, found) && AfterIn().Match(first) is { Success: true } after)
                {
                    Place(after.Groups["rest"].Value, found);
                }

                break;
        }
    }

    // The sentence the pass assigned to a field is read as the answer to that field's question.
    private static void Assigned(OwnerFactQuote fact, AboutMeValues values) => Answer(
        fact.Field switch
        {
            AboutOwnerField.Name => AboutMeKind.CallName,
            AboutOwnerField.Gender => AboutMeKind.Gender,
            _ => AboutMeKind.HomeTown,
        },
        fact.Quote,
        values);

    private static void Name(string name, AboutMeValues found)
    {
        if (!NoNames.Contains(name))
        {
            found.CallName.Add(name);
        }
    }

    private static void Gender(string text, AboutMeValues found)
    {
        if (MaleWord().IsMatch(text))
        {
            found.Gender.Add(Male);
        }

        if (FemaleWord().IsMatch(text))
        {
            found.Gender.Add(Female);
        }

        if (DiverseWord().IsMatch(text))
        {
            found.Gender.Add(Diverse);
        }
    }

    // «1234 Town, Country» in any of its parts; a part that is neither, or a second town, leaves the whole place unread.
    private static bool Place(string text, AboutMeValues found)
    {
        string? postalCode = null, town = null, country = null;
        foreach (var part in text.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            var match = PlacePart().Match(part);
            var name = match.Groups["town"].Value;
            if (!match.Success || (name.Length > 0 && NoNames.Contains(name.Split(' ')[0])))
            {
                return false;
            }

            var isCountry = Countries.Contains(name);
            var said = isCountry ? name : match.Groups["country"].Value;
            if ((said.Length > 0 && (country is not null || !Countries.Contains(said))) || (name.Length > 0 && !isCountry && town is not null))
            {
                return false;
            }

            country = said.Length > 0 ? said : country;
            town = name.Length > 0 && !isCountry ? name : town;
            postalCode = match.Groups["code"].Success ? match.Groups["code"].Value : postalCode;
        }

        Keep(found.PostalCode, postalCode);
        Keep(found.HomeTown, town);
        Keep(found.Country, country);
        return true;
    }

    private static void Keep(HashSet<string> values, string? value)
    {
        if (value is not null)
        {
            values.Add(value);
        }
    }

    private static string Normalized(string text) => Spaces().Replace(text, " ").Trim().TrimEnd('.', '!');

    private const string NameWord = @"\p{Lu}[\p{L}'’\-]+";
    private const string TownWords = @"\p{Lu}[\p{L}'’\-]*\.?(?:(?:\s+(?:am|an|bei|sur|im|ob|de|di|la|le))?\s+\p{Lu}[\p{L}'’\-]*){0,3}";

    [GeneratedRegex(@"(?<!\bSt\.)(?<=[.!?;])\s+|\n")]
    private static partial Regex SentenceEnd();

    [GeneratedRegex(@"\b(?:nicht|nie|kein\w*|nein|not|never|no|pas|jamais|non)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Negation();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();

    [GeneratedRegex(@"(?i:\b(?:nenn(?:t|en Sie)? mich|genannt|call me))\s+(?<name>" + NameWord + ")")]
    private static partial Regex NickName();

    [GeneratedRegex(@"^(?i:ich heisse|ich heiße|ich bin|my name is|i am)\s+(?<name>" + NameWord + @")(?<second>\s+" + NameWord + ")?")]
    private static partial Regex OwnName();

    [GeneratedRegex("^" + NameWord + "$")]
    private static partial Regex OneName();

    [GeneratedRegex(@"^(?:(?:ja|gern|gerne|klar|okay|ok|also|hallo)\b[\s,:]*)+", RegexOptions.IgnoreCase)]
    private static partial Regex YesWords();

    [GeneratedRegex(@"^.*?\bin\s+(?<rest>(?!der\b).+)$")]
    private static partial Regex AfterIn();

    [GeneratedRegex(@"^(?:(?i:PLZ|Postleitzahl)\s*)?(?<code>\d{4,5})?\s*(?:(?i:in der|in the|in|im|en|au)\s+)?(?<town>" + TownWords + @")?(?:\s+(?i:in der|in|en)\s+(?<country>" + NameWord + @"))?(?<=\S)$")]
    private static partial Regex PlacePart();

    [GeneratedRegex(@"\bdu\b", RegexOptions.IgnoreCase)]
    private static partial Regex InformalWord();

    [GeneratedRegex(@"\bSie\b")]
    private static partial Regex FormalWord();

    [GeneratedRegex(@"\b(?:männlich|Mann|male|masculin|maschile)\b", RegexOptions.IgnoreCase)]
    private static partial Regex MaleWord();

    [GeneratedRegex(@"\b(?:weiblich|Frau|female|féminin|femminile)\b", RegexOptions.IgnoreCase)]
    private static partial Regex FemaleWord();

    [GeneratedRegex(@"\b(?:divers|diverse)\b", RegexOptions.IgnoreCase)]
    private static partial Regex DiverseWord();
}
