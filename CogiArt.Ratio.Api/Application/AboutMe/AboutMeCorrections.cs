// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using CogiArt.Common.Api.AboutMe;
using CogiArt.Ratio.Api.Application.Orchestration;

namespace CogiArt.Ratio.Api.Application.AboutMe;

/// <summary>
/// The later corrections of one conversation. A value the code read and a later message takes back is disputed; the code does not
/// read the new one. It comes from the model alone, only when it differs from what the code read and, where it is a name or a
/// town, stands in the words from the correction on. Otherwise the field stays empty.
/// </summary>
internal sealed partial class AboutMeCorrections
{
    private readonly IReadOnlyList<RunMessageView> _messages;
    private readonly AboutMeValues _found;
    private readonly List<int> _corrections = [];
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
        if (Superseded(AboutMeKind.CallName, _found.CallName, model.CallName))
        {
            prefill = prefill with { CallName = Newer(AboutMeKind.CallName, _found.CallName, model.CallName, spoken: true) };
        }

        if (Superseded(AboutMeKind.AddressForm, _found.AddressForm, model.AddressForm))
        {
            prefill = prefill with { AddressForm = Newer(AboutMeKind.AddressForm, _found.AddressForm, model.AddressForm, spoken: false) };
        }

        if (Superseded(AboutMeKind.Gender, _found.Gender, model.Gender))
        {
            prefill = prefill with { Gender = Newer(AboutMeKind.Gender, _found.Gender, model.Gender, spoken: false) };
        }

        if (!Superseded(AboutMeKind.HomeTown, _found.HomeTown, model.HomeTown))
        {
            return prefill;
        }

        // The three parts of a place go together: a new town never stands beside the old postal code.
        var town = Newer(AboutMeKind.HomeTown, _found.HomeTown, model.HomeTown, spoken: true);
        return prefill with
        {
            HomeTown = town,
            PostalCode = town is null || (model.PostalCode is { } code && _found.PostalCode.Contains(code)) ? null : model.PostalCode,
            Country = town is null || model.Country is not { } country || (_found.Country.Contains(country) && !SaidFrom(AboutMeKind.HomeTown, country))
                ? null
                : country,
        };
    }

    private bool Superseded(AboutMeKind kind, HashSet<string> read, string? model) =>
        _withdrawn.ContainsKey(kind)
        || (model is not null && !read.Contains(model) && _found.FirstGiven(kind) is { } given
            && _corrections.Any(index => index > given && Says(AboutMePrefillReader.Speech(_messages[index]), model)));

    private string? Newer(AboutMeKind kind, HashSet<string> read, string? model, bool spoken)
    {
        if (model is null || read.Contains(model))
        {
            return null;
        }

        return !spoken || SaidFrom(kind, model) ? model : null;
    }

    // In the words from the correction on, or from the start where only the model tells of one.
    private bool SaidFrom(AboutMeKind kind, string value) => _messages
        .Skip(_withdrawn.TryGetValue(kind, out var withdrawn) ? withdrawn : _corrections.FirstOrDefault())
        .Any(message => Says(AboutMePrefillReader.Speech(message), value));

    private void Read(int index, string speech)
    {
        var objects = Objection().IsMatch(speech);
        var marked = objects || Marker().IsMatch(speech);
        var named = Kinds()
            .Where(kind => Values(kind).Any(value => AboutMePrefillReader.Negated(speech).Any(sentence => Says(sentence, value))))
            .ToList();
        if (speech.Length == 0 || (!marked && named.Count == 0))
        {
            return;
        }

        _corrections.Add(index);
        if (TownWords().IsMatch(speech))
        {
            named.Add(AboutMeKind.HomeTown);
        }

        if (NameWords().IsMatch(speech))
        {
            named.Add(AboutMeKind.CallName);
        }

        if (GenderWords().IsMatch(speech))
        {
            named.Add(AboutMeKind.Gender);
        }

        if (AddressWords().IsMatch(speech))
        {
            named.Add(AboutMeKind.AddressForm);
        }

        // «Nein, ich meinte …» names no field: said right after a value it means that one.
        if (named.Count == 0 && objects)
        {
            named.AddRange(Kinds().Where(kind => _found.FirstGiven(kind) is { } given && given == SpokenBefore(index)));
        }

        foreach (var kind in named.Where(kind => _found.FirstGiven(kind) < index))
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

    [GeneratedRegex(@"^\W*(?:nein|nee|nei|doch nicht)\b|\b(?:sondern|umgezogen)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Marker();

    [GeneratedRegex(@"^\W*falsch\b|\b(?:ich meinte|stimmt nicht|(?:ist|war) falsch|korrektur)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Objection();

    [GeneratedRegex(@"\b(?:wohne|lebe|wohnort|umgezogen|gezogen|postleitzahl|plz)\b", RegexOptions.IgnoreCase)]
    private static partial Regex TownWords();

    [GeneratedRegex(@"\b(?:heisse|heiße|nenn\w*|genannt|name)\b", RegexOptions.IgnoreCase)]
    private static partial Regex NameWords();

    [GeneratedRegex(@"\b(?:männlich|weiblich|divers\w*|neutral)\b", RegexOptions.IgnoreCase)]
    private static partial Regex GenderWords();

    [GeneratedRegex(@"\b(?:duz|siez)\w*", RegexOptions.IgnoreCase)]
    private static partial Regex AddressWords();
}
