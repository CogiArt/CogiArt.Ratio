// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using CogiArt.Common.Api.AboutMe;
using CogiArt.Ratio.Api.Application.Orchestration;

namespace CogiArt.Ratio.Api.Application.AboutMe;

/// <summary>
/// Puts what the code read and what the model read together. The model's value counts, for a name or town only when it stands in the
/// person's words, in whichever message; without one the code's value stays, unless a message took it back: then the field is empty.
/// What takes a value back is a signal word, the old value beside a «not», or a word for another way of writing or address.
/// Postal code, town and country go together: a new town never stands beside an old postal code or country.
/// </summary>
internal sealed partial class AboutMeCorrections
{
    private readonly IReadOnlyList<RunMessageView> _messages;
    private readonly AboutMeValues _found;
    private readonly Dictionary<AboutMeKind, int> _withdrawn = [];

    /// <param name="messages">The messages of the conversation, oldest first</param>
    /// <param name="found">What the code read; the fields taken back are disputed in it</param>
    public AboutMeCorrections(IReadOnlyList<RunMessageView> messages, AboutMeValues found)
    {
        _messages = messages;
        _found = found;
        for (var index = 0; index < messages.Count; index++)
        {
            Read(index, AboutMePrefillReader.Speech(messages[index]));
        }
    }

    /// <summary>The model's value where it counts, else the code's; occupation, pastimes, subjects and work place are the model's alone.</summary>
    /// <param name="read">What the code read, without the disputed fields</param>
    /// <param name="model">What the model read</param>
    public AboutMePrefill Apply(AboutMePrefill read, AboutMePrefill model)
    {
        // «neutral» is read as nothing to fill in; the model alone does not overrule it, only a later word does.
        var staysNeutral = _found.Gender.Contains(AboutMePrefillReader.Neutral) && !_withdrawn.ContainsKey(AboutMeKind.Gender);
        return Place(read, model) with
        {
            CallName = Said(model.CallName) ?? read.CallName,
            AddressForm = model.AddressForm ?? read.AddressForm,
            Gender = staysNeutral ? null : model.Gender ?? read.Gender,
        };
    }

    // The model's answer with the place that counts.
    private AboutMePrefill Place(AboutMePrefill read, AboutMePrefill model)
    {
        var country = Said(model.Country);
        if (Said(model.HomeTown) is not { } town)
        {
            var fills = model.HomeTown is null && _found.HomeTown.Count <= 1 && !_found.Disputed.Contains(AboutMeKind.HomeTown)
                && Agree(read.PostalCode, model.PostalCode) && Agree(read.Country, country);
            return model with
            {
                HomeTown = read.HomeTown,
                PostalCode = read.PostalCode ?? (fills ? model.PostalCode : null),
                Country = read.Country ?? (fills ? country : null),
            };
        }

        if (_found.HomeTown.Count > 1 || (_found.HomeTown.Count == 1 && !_found.HomeTown.Contains(town)))
        {
            return model with
            {
                HomeTown = town,
                PostalCode = Current(_found.PostalCode, model.PostalCode),
                Country = Current(_found.Country, country),
            };
        }

        // The same town: a part the model leaves out stays, but no postal code said without a town; a new one replaces only the old one.
        var withdrawn = _withdrawn.ContainsKey(AboutMeKind.HomeTown);
        var newCode = withdrawn || _found.PostalCode.Count == 0 ? model.PostalCode : Said(model.PostalCode);
        return model with
        {
            HomeTown = town,
            PostalCode = newCode ?? (withdrawn || !_found.PostalCodeWithTown ? null : Single(_found.PostalCode)),
            Country = country ?? Single(_found.Country),
        };
    }

    private string? Said(string? value) => value is not null && _messages.Any(message => Says(AboutMePrefillReader.Speech(message), value)) ? value : null;

    // Beside a new town a part read with the old one counts only when it was said again.
    private string? Current(HashSet<string> read, string? value) =>
        value is null || (read.Contains(value) && !SaidFrom(AboutMeKind.HomeTown, value)) ? null : value;

    private static string? Single(HashSet<string> values) => values.Count == 1 ? values.First() : null;

    private static bool Agree(string? read, string? model) =>
        read is null || model is null || string.Equals(read, model, StringComparison.OrdinalIgnoreCase);

    // In the words from the withdrawal on, else in those after the message the code first read.
    private bool SaidFrom(AboutMeKind kind, string value) => _messages
        .Skip(_withdrawn.TryGetValue(kind, out var withdrawn) ? withdrawn : _found.FirstGiven(kind) + 1 ?? 0)
        .Any(message => Says(AboutMePrefillReader.Speech(message), value));

    private void Read(int index, string speech)
    {
        // A word for another form than the one read takes that one back, with or without a signal word.
        var genders = AboutMePrefillReader.GendersNamed(speech).ToList();
        WithdrawForm(index, AboutMeKind.Gender, _found.Gender, genders);
        WithdrawForm(index, AboutMeKind.AddressForm, _found.AddressForm, AboutMePrefillReader.AddressFormsNamed(speech));
        var objects = Objection().IsMatch(speech);
        var marked = objects || Marker().IsMatch(speech);
        var named = Kinds()
            .Where(kind => Values(kind).Any(value => AboutMePrefillReader.Negated(speech).Any(sentence => Says(sentence, value))))
            .ToList();
        if (speech.Length == 0 || (!marked && named.Count == 0))
        {
            return;
        }

        if (TownWords().IsMatch(speech))
        {
            named.Add(AboutMeKind.HomeTown);
        }

        if (NameWords().IsMatch(speech))
        {
            named.Add(AboutMeKind.CallName);
        }

        // «Nein, ich meinte …» names no field: said right after a value it means that one.
        if (named.Count == 0 && genders.Count == 0 && objects)
        {
            named.AddRange(Kinds().Where(kind => _found.FirstGiven(kind) is { } given && given == SpokenBefore(index)));
        }

        foreach (var kind in named)
        {
            Withdraw(index, kind);
        }
    }

    /// <summary>Whether the words object to what was said before them.</summary>
    internal static bool Objects(string speech) =>
        Objection().IsMatch(speech) || Marker().IsMatch(speech) || AboutMePrefillReader.Negated(speech).Any();

    private void WithdrawForm(int index, AboutMeKind kind, HashSet<string> read, IEnumerable<string> named)
    {
        if (named.Any(form => !read.Contains(form)))
        {
            Withdraw(index, kind);
        }
    }

    private void Withdraw(int index, AboutMeKind kind)
    {
        if (_found.FirstGiven(kind) < index)
        {
            _found.Dispute(kind, index);
            _withdrawn.TryAdd(kind, index);
        }
    }

    private int SpokenBefore(int index) =>
        Enumerable.Range(0, index).LastOrDefault(earlier => AboutMePrefillReader.Speech(_messages[earlier]).Length > 0, -1);

    private static IEnumerable<AboutMeKind> Kinds() =>
        [AboutMeKind.CallName, AboutMeKind.AddressForm, AboutMeKind.Gender, AboutMeKind.HomeTown];

    private IEnumerable<string> Values(AboutMeKind kind) => kind switch
    {
        AboutMeKind.CallName => _found.CallName,
        AboutMeKind.HomeTown => _found.HomeTown.Concat(_found.PostalCode),
        _ => [],
    };

    private static bool Says(string speech, string value) => Regex.IsMatch(
        speech, @"(?<![\p{L}\p{N}])" + Regex.Escape(value) + @"(?![\p{L}\p{N}])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    [GeneratedRegex(@"^\W*(?:nein|nee|nei|doch nicht)\b|\bumgezogen\b", RegexOptions.IgnoreCase)]
    private static partial Regex Marker();

    [GeneratedRegex(@"^\W*falsch\b|\b(?:ich meinte|stimmt nicht|(?:ist|war) falsch|korrektur)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Objection();

    [GeneratedRegex(@"\b(?:wohne|lebe|wohnort|umgezogen|gezogen|postleitzahl|plz)\b", RegexOptions.IgnoreCase)]
    private static partial Regex TownWords();

    [GeneratedRegex(@"\b(?:heisse|heiße|nenn\w*|genannt|name)\b", RegexOptions.IgnoreCase)]
    private static partial Regex NameWords();
}
