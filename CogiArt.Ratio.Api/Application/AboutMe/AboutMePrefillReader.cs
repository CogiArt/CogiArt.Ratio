// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using CogiArt.Common.Api.AboutMe;
using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Domain.Memory;

namespace CogiArt.Ratio.Api.Application.AboutMe;

/// <summary>
/// Reads the pre-fill for «About me» by code from the owner's own words of one conversation: speech and heard segments only, never pasted text
/// and never a word of Ratio, but for the spelling of a torn word (<see cref="AboutMeSpelling"/>). A field comes from the answer to the fixed question Ratio asked just before, and from the whole sentence
/// around a quote the memory pass assigned to it. Only clear short forms count, in doubt it stays empty; negations and questions say
/// nothing; two different values leave the field empty. So does an assigned sentence that gives no value in a message after the one
/// that gave the value (a correction that cannot be read), for the town with postal code and country. What a model read from the same
/// words comes first (<see cref="AboutMeCorrections"/>); occupation, pastimes, subjects and work place come from it alone. The name to
/// be called starts with a capital letter. What the house would refuse to save is not suggested, for the place as a whole.
/// The street comes from <see cref="AboutMeStreets"/>. Who goes on after «Ich sage du; …» without any word for the other form is addressed with «du».
/// </summary>
public static partial class AboutMePrefillReader
{
    internal const string Informal = "informal";
    internal const string Formal = "formal";
    internal const string Female = "female";
    internal const string Male = "male";
    internal const string Diverse = "diverse";
    internal const string Neutral = "neutral";

    private static readonly HashSet<string> Countries = new(StringComparer.OrdinalIgnoreCase)
    {
        "Schweiz", "Suisse", "Svizzera", "Switzerland", "Liechtenstein", "Deutschland", "Allemagne", "Germania", "Germany", "Österreich",
        "Autriche", "Austria", "Frankreich", "France", "Francia", "Italien", "Italie", "Italia", "Italy", "Luxemburg", "Luxembourg",
        "Belgien", "Niederlande", "Spanien", "Portugal", "England", "Grossbritannien", "USA",
    };

    private static readonly HashSet<string> NoNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "Ja", "Nein", "Gern", "Gerne", "Klar", "Okay", "Ok", "Gut", "Du", "Sie", "Weiter", "Genug", "Hallo", "Danke", "Passt", "Egal", "Später",
        "Frau", "Herr", "Stopp", "Stop", "Halt", "Abbrechen", "Abbruch", "Warum", "Wozu", "Wieso", "Weshalb", "Was", "Wie", "Wer", "Wo",
        "Nichts", "Niemand", "Privat", "Geheim", "Kein", "Keine", "Keinen", "Moment", "Nee", "Herrn", "Überspringen",
    };

    // Answers that avoid the question, or a word for an earlier home or the work place: no bare name and no town, though «Nenn mich Jo» stays a name.
    private static readonly HashSet<string> Evasive = new(StringComparer.OrdinalIgnoreCase)
    {
        "Nö", "Jo", "Sicher", "Vielleicht", "Nix", "Irgendwo", "Hier", "Daheim", "Unterschiedlich",
        "Früher", "Vorher", "Zuletzt", "Ehemals", "Damals", "Bisher", "Büro", "Firma", "Arbeit",
    };

    /// <param name="messages">The messages of the conversation, oldest first</param>
    /// <param name="facts">Sentences the memory pass assigned to a field; one counts only when it stands in the owner's speech here</param>
    /// <param name="model">What a model read from the same words, checked; null without one</param>
    public static AboutMePrefill Read(IReadOnlyList<RunMessageView> messages, IReadOnlyList<OwnerFactQuote> facts, AboutMePrefill? model = null)
    {
        var found = new AboutMeValues();
        var sentences = new List<(int Message, string Text)>();
        for (var index = 0; index < messages.Count; index++)
        {
            var speech = Speech(messages[index]);
            if (speech.Length == 0)
            {
                continue;
            }

            sentences.AddRange(SentenceEnd().Split(speech).Select(sentence => (index, sentence)));
            if (AskedBefore(messages, index) is { } asked)
            {
                var read = new AboutMeValues();
                Answer(asked.Kind, asked.BareYesMeans, speech, read);
                found.Add(asked.Kind, index, read);
            }
        }

        // All values first: whether a sentence without one is a later correction depends on where the values came from.
        foreach (var (kind, message) in facts.SelectMany(fact => Assigned(fact, sentences, found)).ToList())
        {
            found.Dispute(kind, message);
        }

        // Only where the model is asked: the offer of the card, read without it, must not vanish for a correction the model can read.
        var corrections = model is null ? null : new AboutMeCorrections(messages, found);
        model = model is null ? null : model with { CallName = Capitalised(Unevasive(model.CallName)), HomeTown = Unevasive(model.HomeTown) };

        // Two towns: the postal code and the country may belong to either.
        var oneTown = found.HomeTown.Count <= 1 && !found.Disputed.Contains(AboutMeKind.HomeTown);
        var gender = Only(found, found.Gender, AboutMeKind.Gender);
        var byCode = new AboutMePrefill(
            Only(found, found.CallName, AboutMeKind.CallName),
            Only(found, found.AddressForm, AboutMeKind.AddressForm) ?? (GoesOnWithDu(messages, found) ? Informal : null),
            gender == Neutral ? null : gender,
            oneTown && found.PostalCode.Count == 1 ? found.PostalCode.First() : null,
            Only(found, found.HomeTown, AboutMeKind.HomeTown),
            oneTown ? Only(found, found.Country, AboutMeKind.Country) : null);
        var prefill = model is null || corrections is null ? byCode : corrections.Apply(byCode, model);
        var (firstName, lastName) = AboutMeFullName.Read(messages);
        prefill = prefill with
        {
            Hobby = AboutMeSpelling.Corrected(prefill.Hobby, AboutMeKinds.MaxLength(AboutMeKind.Hobby), messages),
            FirstName = firstName,
            LastName = lastName,
        };
        var townInDoubt = found.HomeTown.Count > 1 || found.Disputed.Contains(AboutMeKind.HomeTown);
        var streets = new AboutMeStreets(messages);
        var street = streets.Beside(prefill.HomeTown, townInDoubt);
        return Saveable(prefill with { Street = street, StreetUnclear = street is null && streets.Named ? true : null });
    }

    // Checked by the house's own rules, so that one refused value never stops the card from saving.
    private static AboutMePrefill Saveable(AboutMePrefill prefill)
    {
        static string? Kept(AboutMeKind kind, string? value) => AboutMeRules.Clean(kind, value) is { Length: > 0 } kept ? kept : null;

        // The postal code needs no check: code and model give four or five digits only.
        var placeRefused = new[]
        {
            (Kind: AboutMeKind.HomeTown, Value: prefill.HomeTown),
            (Kind: AboutMeKind.Country, Value: prefill.Country),
        }.Any(part => part.Value is not null && Kept(part.Kind, part.Value) is null);

        return new AboutMePrefill(
            Kept(AboutMeKind.CallName, prefill.CallName),
            Kept(AboutMeKind.AddressForm, prefill.AddressForm),
            Kept(AboutMeKind.Gender, prefill.Gender),
            placeRefused ? null : prefill.PostalCode,
            placeRefused ? null : Kept(AboutMeKind.HomeTown, prefill.HomeTown),
            placeRefused ? null : Kept(AboutMeKind.Country, prefill.Country),
            Kept(AboutMeKind.Occupation, prefill.Occupation),
            Kept(AboutMeKind.Hobby, prefill.Hobby),
            Kept(AboutMeKind.WorkPlace, prefill.WorkPlace),
            placeRefused ? null : prefill.Street,
            Kept(AboutMeKind.FirstName, prefill.FirstName),
            Kept(AboutMeKind.LastName, prefill.LastName),
            prefill.StreetUnclear);
    }

    /// <summary>The sentences of the words that hold a negation.</summary>
    internal static IEnumerable<string> Negated(string speech) => SentenceEnd().Split(speech).Where(sentence => Negation().IsMatch(sentence));

    /// <summary>The owner's own words of a message: speech and heard segments alone, empty for a message of Ratio.</summary>
    internal static string Speech(RunMessageView message) => message.Role != RunMessageRole.Owner
        ? string.Empty
        : string.Join('\n', message.Segments.Where(segment => segment.IsOwnersRequest).Select(segment => segment.Text));

    /// <summary>The fixed question the message at the index answers, or null.</summary>
    internal static OnboardingQuestion? AskedBefore(IReadOnlyList<RunMessageView> messages, int index) => index > 0 ? Asked(messages[index - 1]) : null;

    // Decided by code, never by the model: any «Sie», any word about the form, in the four languages, or a «du» beside a «not» leaves it open.
    private static bool GoesOnWithDu(IReadOnlyList<RunMessageView> messages, AboutMeValues found)
    {
        var opening = messages.TakeWhile(message => message.Role != RunMessageRole.Assistant
            || !message.Text.Contains(OnboardingQuestions.OpeningAddress, StringComparison.Ordinal)).Count();
        return found.AddressForm.Count == 0
            && Enumerable.Range(0, messages.Count).Any(index => index > opening && AskedBefore(messages, index) is not null && Answers(Speech(messages[index])))
            && !messages.Select(Speech).Any(speech => OtherForm().IsMatch(speech) || PoliteForm().IsMatch(speech) || Negated(speech).Any(sentence => Du().IsMatch(sentence)));
    }

    /// <summary>Whether a word is no name even behind «Nenn mich …», where «Jo» is one.</summary>
    internal static bool IsNeverName(string word) => NoNames.Contains(word);

    /// <summary>Whether a word is a title or a word of an answer, and no name.</summary>
    internal static bool IsNoName(string word) => NoNames.Contains(word) || Evasive.Contains(word);

    private static string? Unevasive(string? value) => value is not null && Evasive.Contains(value.Split(' ')[0]) ? null : value;

    private static string? Capitalised(string? name) => name is { Length: > 0 } ? char.ToUpperInvariant(name[0]) + name[1..] : name;

    /// <summary>Whether an answer says anything: a part of it that is no question, no negation and no word that only skips or ends.</summary>
    internal static bool Answers(string speech) => SentenceEnd().Split(speech)
        .Where(sentence => !sentence.TrimEnd().EndsWith('?'))
        .SelectMany(sentence => sentence.Split([',', ';'], StringSplitOptions.TrimEntries))
        .Select(part => part.TrimEnd('.', '!').Trim())
        .Any(part => part.Length > 0 && !Negation().IsMatch(part) && !Declining().IsMatch(part));

    private static string? Only(AboutMeValues found, HashSet<string> values, AboutMeKind kind) =>
        !found.Disputed.Contains(kind) && values.Count == 1 && values.First().Length <= AboutMeKinds.MaxLength(kind) ? values.First() : null;

    private static OnboardingQuestion? Asked(RunMessageView previous)
    {
        if (previous.Role != RunMessageRole.Assistant)
        {
            return null;
        }

        var asked = OnboardingQuestions.All.Where(question => previous.Text.Contains(question.Fragment, StringComparison.Ordinal)).ToList();
        return asked.Select(question => question.Kind).Distinct().Count() == 1 ? asked[0] : null;
    }

    /// <summary>The sentences that say something: no question and no negation, without their full stop.</summary>
    internal static IEnumerable<string> Sentences(string speech) =>
        Parts(speech).Select(part => part.Trim().TrimEnd('.', '!'))
            .Where(part => part.Length > 0 && !part.EndsWith('?') && !Negation().IsMatch(part));

    /// <summary>Everything said, sentence by sentence, also questions and what is denied.</summary>
    internal static string[] Parts(string speech) => SentenceEnd().Split(speech);

    /// <summary>The sentence without a «Ja» or a greeting at its start.</summary>
    internal static string WithoutYes(string sentence) => YesWords().Replace(sentence, string.Empty);

    private static void Answer(AboutMeKind asked, string? bareYes, string speech, AboutMeValues found)
    {
        var sentences = Sentences(speech).ToList();
        if (sentences.Count == 0)
        {
            return;
        }

        var whole = speech.Trim().TrimEnd('.', '!');
        var clear = string.Join(' ', sentences);
        var first = WithoutYes(sentences[0]);
        switch (asked)
        {
            case AboutMeKind.CallName:
                if (NickName().Match(clear) is { Success: true } nick)
                {
                    Name(nick.Groups["name"].Value, found);
                }
                else if (OwnName().Match(first) is { Success: true } own)
                {
                    Name(own.Groups["name"].Value, found);
                }
                else if (OneName().IsMatch(first) && !Evasive.Contains(first))
                {
                    Name(first, found);
                }

                break;
            case AboutMeKind.AddressForm:
                Address(whole, clear, bareYes, found);
                break;
            case AboutMeKind.Gender:
                if (NeutralWord().IsMatch(speech))
                {
                    found.Gender.Add(Neutral);
                }
                else if (GenderForm().Match(YesWords().Replace(whole, string.Empty)) is { Success: true } gender)
                {
                    Gender(gender.Groups["word"].Value, found);
                }

                break;
            case AboutMeKind.HomeTown:
                // «Street 7. 1234 Town.»: with the street alone in the first sentence, the place stands in the next.
                if (AboutMeStreets.Split(first) is { } home
                    && Place(home.Place.Length > 0 ? home.Place : sentences.ElementAtOrDefault(1) ?? string.Empty, found))
                {
                    break;
                }

                Place(LivesIn().Match(first) is { Success: true } lives ? lives.Groups["rest"].Value : first, found);
                break;
        }
    }

    // A pronoun alone is no choice: «duzen»/«siezen» say it, else only a short form that is the whole answer.
    private static void Address(string whole, string clear, string? bareYes, AboutMeValues found)
    {
        var informal = InformalVerb().IsMatch(clear);
        var formal = FormalVerb().IsMatch(clear);
        // «Hör auf mich zu siezen» names the form that is not wanted.
        if ((informal || formal) && Stopping().IsMatch(clear))
        {
            return;
        }

        if (informal)
        {
            found.AddressForm.Add(Informal);
        }

        if (formal)
        {
            found.AddressForm.Add(Formal);
        }

        if (informal || formal)
        {
            return;
        }

        if (ShortAddress().Match(whole) is { Success: true } chosen)
        {
            found.AddressForm.Add(string.Equals(chosen.Groups["form"].Value, "du", StringComparison.OrdinalIgnoreCase) ? Informal : Formal);
        }
        else if (bareYes is not null && BareYes().IsMatch(whole))
        {
            found.AddressForm.Add(bareYes);
        }
    }

    // The whole sentence the quote stands in is read, as the answer to that field's question: the quote alone may drop a «not».
    private static List<(AboutMeKind Kind, int Message)> Assigned(
        OwnerFactQuote fact, IReadOnlyList<(int Message, string Text)> sentences, AboutMeValues found)
    {
        var unread = new List<(AboutMeKind, int)>();
        // Job and pastime come from the model alone.
        if (fact.Field is AboutOwnerField.Occupation or AboutOwnerField.Hobby)
        {
            return unread;
        }

        var kind = fact.Field switch
        {
            AboutOwnerField.Name => AboutMeKind.CallName,
            AboutOwnerField.Gender => AboutMeKind.Gender,
            _ => AboutMeKind.HomeTown,
        };
        foreach (var part in SentenceEnd().Split(fact.Quote))
        {
            var quote = new Regex(@"(?<![\p{L}\p{N}])" + Regex.Escape(Normalized(part)) + @"(?![\p{L}\p{N}])");
            foreach (var (message, sentence) in sentences.Where(sentence => quote.IsMatch(Normalized(sentence.Text))))
            {
                var read = new AboutMeValues();
                Answer(kind, null, sentence, read);
                if (!found.Add(kind, message, read))
                {
                    unread.Add((kind, message));
                }
            }
        }

        return unread;
    }

    private static void Name(string name, AboutMeValues found)
    {
        if (!NoNames.Contains(name))
        {
            found.CallName.Add(name);
        }
    }

    private static void Gender(string word, AboutMeValues found) => found.Gender.Add(GenderOf(word));

    private static string GenderOf(string word) => word.ToLowerInvariant() switch
    {
        "männlich" or "mann" or "male" => Male,
        "weiblich" or "frau" or "female" => Female,
        _ => Diverse,
    };

    /// <summary>The ways of writing about the person that the words name by their own word, «neutral» among them.</summary>
    internal static IEnumerable<string> GendersNamed(string speech) => GenderWord().Matches(speech)
        .Select(match => NeutralWord().IsMatch(match.Value) ? Neutral : GenderOf(match.Value));

    /// <summary>The address forms the words ask for with «duzen» or «siezen»; «Hör auf zu siezen» asks for the other one.</summary>
    internal static IEnumerable<string> AddressFormsNamed(string speech)
    {
        var stopping = Stopping().IsMatch(speech);
        if (InformalVerb().IsMatch(speech))
        {
            yield return stopping ? Formal : Informal;
        }

        if (FormalVerb().IsMatch(speech))
        {
            yield return stopping ? Informal : Formal;
        }
    }

    // «1234 Town, Country» in any of its parts; a part that is neither, or a second town, leaves the whole place unread.
    internal static bool Place(string text, AboutMeValues found)
    {
        string? postalCode = null, town = null, country = null;
        foreach (var part in text.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            var match = PlacePart().Match(part);
            var name = match.Groups["town"].Value;
            if (!match.Success || (name.Length > 0 && (NoNames.Contains(name.Split(' ')[0]) || Evasive.Contains(name.Split(' ')[0]))))
            {
                return false;
            }

            var words = name.Split(' ');
            if (words.Length > 1 && Countries.Contains(words[^1]) && !match.Groups["country"].Success)
            {
                if (country is not null)
                {
                    return false;
                }

                country = words[^1];
                name = string.Join(' ', words[..^1]);
            }

            var isCountry = Countries.Contains(name);
            // «Burgdorf BE», «Kopenhagen Dänemark»: of several words only a known compound is one town.
            if (!isCountry && name.Contains(' ') && !CompoundTown().IsMatch(name))
            {
                return false;
            }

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

    [GeneratedRegex(@"(?<!\bSt\.|[Ss]tr\.)(?<=[.!?;])\s+|\n")]
    private static partial Regex SentenceEnd();

    [GeneratedRegex(@"\b(?:nicht|nie|kein\w*|nein|not|never|no|pas|jamais|non)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Negation();

    [GeneratedRegex(@"^(?:(?:weiter|genug fragen|genug|das reicht|nächste frage|das ist privat|das geht (?:dich|sie) nichts an|hör auf|schluss|rien|niente|nein|nee|stopp?|halt|überspringen wir|überspringen|später|egal|privat|geheim|nichts|ja|ok|okay|danke|bitte|skip|next|enough|thanks|thank you|suivant|assez|merci|avanti|basta|grazie)(?:\s+(?:davon|damit|bitte|danke))?[\s.!]*)+$", RegexOptions.IgnoreCase | RegexOptions.NonBacktracking)]
    private static partial Regex Declining();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();

    [GeneratedRegex(@"(?i:\b(?:nenn(?:t|en Sie)? mich|genannt|call me)(?:\s+(?:bitte|einfach|doch|gern|gerne|lieber|please|just|simply))*)\s+(?<name>" + NameWord + ")")]
    private static partial Regex NickName();

    [GeneratedRegex(@"^(?i:ich heisse|ich heiße|my name is)\s+(?<name>" + NameWord + ")$")]
    private static partial Regex OwnName();

    [GeneratedRegex("^" + NameWord + "$")]
    private static partial Regex OneName();

    [GeneratedRegex(@"^(?:(?:ja|gern|gerne|klar|okay|ok|also|hallo)\b[\s,:]*)+", RegexOptions.IgnoreCase)]
    private static partial Regex YesWords();

    [GeneratedRegex(@"^ich (?:wohne|lebe)\b.*?\bin\s+(?<rest>(?!der\b).+)$", RegexOptions.IgnoreCase)]
    private static partial Regex LivesIn();

    [GeneratedRegex(@"^(?:(?i:PLZ|Postleitzahl)\s*)?(?<code>\d{4,5})?\s*(?:(?i:in der|in the|in|im|en|au)\s+)?(?<town>" + TownWords + @")?(?:\s+(?i:in der|in|en)\s+(?<country>" + NameWord + @"))?(?<=\S)$")]
    private static partial Regex PlacePart();

    [GeneratedRegex(@"^(?:Bad|St\.?|Sankt|San|Santa|Saint|Sainte|La|Le|Les|Los|New|Neu|Alt|Ober|Unter|Nieder|Gross|Klein|Port)\s|\s(?:am|an|bei|sur|im|ob|de|di|la|le)\s")]
    private static partial Regex CompoundTown();

    [GeneratedRegex(@"\blassen\b|\blasst? das\b|\baufhör|\baufzuhören|\bhör\w*\b.*\bauf\b", RegexOptions.IgnoreCase)]
    private static partial Regex Stopping();

    [GeneratedRegex(@"\bduz\w*", RegexOptions.IgnoreCase)]
    private static partial Regex InformalVerb();

    [GeneratedRegex(@"\b(?:(?i:sie|ihnen|duz\w*|siez\w*)|Ihr\w*)\b")]
    private static partial Regex OtherForm();

    [GeneratedRegex(@"\b(?:f(?:ö|oe)rmlich\w*|formell\w*|h(?:ö|oe)flich\w*|formal\w*|polite\w*|formel(?:le)?(?:ment)?|poli(?:e|ment|tesse)?|vous|votre|vos|(?:vouv|vouss|tut)o[yi]\w*|lei|cortes\w*|d(?:ar\w*|ai|iamo\w*) del tu)\b", RegexOptions.IgnoreCase)]
    private static partial Regex PoliteForm();

    [GeneratedRegex(@"\bdu\b", RegexOptions.IgnoreCase)]
    private static partial Regex Du();

    [GeneratedRegex(@"\bsiez\w*", RegexOptions.IgnoreCase)]
    private static partial Regex FormalVerb();

    [GeneratedRegex(@"^(?:(?:ja|gern|gerne|lieber|bitte)\b[\s,]*)*(?<form>du|sie)(?:\s+ist\s+(?:recht|gut|ok|okay))?$", RegexOptions.IgnoreCase)]
    private static partial Regex ShortAddress();

    [GeneratedRegex(@"^(?:(?:ja|gern|gerne|passt|klar|okay|ok|das ist recht)\b[\s,.!]*)+$", RegexOptions.IgnoreCase)]
    private static partial Regex BareYes();

    // Whole words only: «der männliche Typ» and «diverse Sachen» name no way of writing.
    [GeneratedRegex(@"\b(?:männlich|weiblich|divers|neutral)\b", RegexOptions.IgnoreCase)]
    private static partial Regex GenderWord();

    [GeneratedRegex(@"\bneutral", RegexOptions.IgnoreCase)]
    private static partial Regex NeutralWord();

    [GeneratedRegex(@"^(?:(?:lieber|bitte|eher)\b[\s,]*)*(?:ich bin\s+(?:eine?\s+)?)?(?<word>männlich|weiblich|diverse?|mann|frau|male|female)(?:\s+bitte)?$", RegexOptions.IgnoreCase)]
    private static partial Regex GenderForm();
}
