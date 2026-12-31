// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using CogiArt.Common.Api.AboutMe;
using CogiArt.Ratio.Api.Application.Orchestration;

namespace CogiArt.Ratio.Api.Application.AboutMe;

/// <summary>
/// What a conversation says later than the values the code read. A name or town the model gives that differs from the code's and
/// stands in a later message replaces it, with or without a signal word. A value a message takes back is disputed: its field
/// takes the model's new value or stays empty. The code never reads the new value itself, so without the model's answer only
/// what a signal word or the old value beside a «not» takes back goes; a new value said plainly stays unseen. Way of writing
/// and address form are no words of the person, so there the model's value counts, also against the code's.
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

    /// <summary>Puts the model's value, or nothing, in every field the conversation corrected.</summary>
    /// <param name="prefill">What code and model gave so far</param>
    /// <param name="model">What the model read</param>
    public AboutMePrefill Apply(AboutMePrefill prefill, AboutMePrefill model)
    {
        // A new postal code for the same town changes nothing else about the place.
        var postalCodeOnly = model is { PostalCode: { } newCode, HomeTown: { } same } && _found.PostalCode.Count > 0
            && !_found.PostalCode.Contains(newCode) && _found.HomeTown.Contains(same) && SaidFrom(AboutMeKind.HomeTown, newCode);

        if (Superseded(AboutMeKind.CallName, _found.CallName, model.CallName))
        {
            prefill = prefill with { CallName = Newer(AboutMeKind.CallName, _found.CallName, model.CallName) };
        }

        prefill = prefill with
        {
            AddressForm = Chosen(AboutMeKind.AddressForm, prefill.AddressForm, model.AddressForm),
            // «neutral» is read as nothing to fill in; the model alone does not overrule it, only a later word does.
            Gender = Chosen(AboutMeKind.Gender, prefill.Gender,
                _found.Gender.Contains(AboutMePrefillReader.Neutral) && !_withdrawn.ContainsKey(AboutMeKind.Gender) ? null : model.Gender),
        };

        if (postalCodeOnly)
        {
            var keptCountry = model.Country ?? (_found.Country.Count == 1 ? _found.Country.First() : null);
            return prefill with { PostalCode = model.PostalCode, HomeTown = model.HomeTown, Country = keptCountry };
        }

        if (!Superseded(AboutMeKind.HomeTown, _found.HomeTown, model.HomeTown))
        {
            return prefill;
        }

        // The three parts of a place go together: a new town never stands beside the old postal code.
        var town = Newer(AboutMeKind.HomeTown, _found.HomeTown, model.HomeTown);
        return prefill with
        {
            HomeTown = town,
            PostalCode = town is null || (model.PostalCode is { } code && _found.PostalCode.Contains(code)) ? null : model.PostalCode,
            Country = town is null || model.Country is not { } country || (_found.Country.Contains(country) && !SaidFrom(AboutMeKind.HomeTown, country))
                ? null
                : country,
        };
    }

    private string? Chosen(AboutMeKind kind, string? read, string? model) =>
        model ?? (_withdrawn.ContainsKey(kind) ? null : read);

    // Name and town are words of the person, so a later one shows itself.
    private bool Superseded(AboutMeKind kind, HashSet<string> read, string? model) =>
        _withdrawn.ContainsKey(kind) || (read.Count > 0 && model is not null && !read.Contains(model) && SaidFrom(kind, model));

    private string? Newer(AboutMeKind kind, HashSet<string> read, string? model) =>
        model is not null && !read.Contains(model) && SaidFrom(kind, model) ? model : null;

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
