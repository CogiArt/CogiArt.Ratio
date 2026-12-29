// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.Memory;
using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Domain.Constants;

namespace CogiArt.Ratio.Api.Application.Actions;

/// <summary>
/// Looks one call's text values up in the places a value can come from, after collapsing blanks, by an exact ordinal match. A value
/// shorter than <see cref="ActionRecordLimits.ComparedValueMinChars"/> (chance hits) or longer than
/// <see cref="ActionRecordLimits.ComparedValueMaxChars"/> is not compared. Each place is prepared once per call and holds at most
/// <see cref="ActionRecordLimits.SearchedMaxCharsPerPlace"/> characters, the newest texts first, so one value costs at most
/// (value length x searched characters) per place.
/// </summary>
/// <param name="collect">Collects the places of this call</param>
/// <param name="failed">Told what failed; the value then counts as not compared</param>
internal sealed class ArgumentPlaces(Func<ActionSearchTexts> collect, Action<Exception> failed)
{
    private const string TextSeparator = "\n";

    private (ActionOrigins Origin, string Text)[]? _places;

    /// <param name="read">Reads the argument's text, or null for a value that is no text</param>
    public (ActionOrigins Origin, bool Compared) Find(Func<string?> read)
    {
        try
        {
            return Compare(read());
        }
        catch (Exception exception)
        {
            failed(exception);
            return (ActionOrigins.None, false);
        }
    }

    private (ActionOrigins Origin, bool Compared) Compare(string? value)
    {
        if (value is null || value.Length > ActionRecordLimits.ComparedValueMaxChars)
        {
            return (ActionOrigins.None, false);
        }

        var wanted = MemoryQuote.Normalize(value);
        if (wanted.Length < ActionRecordLimits.ComparedValueMinChars)
        {
            return (ActionOrigins.None, false);
        }

        var origin = ReadableNames.IsPlaceholder(wanted) ? ActionOrigins.Placeholder : ActionOrigins.None;
        foreach (var (place, text) in _places ??= Prepare())
        {
            if (text.Contains(wanted, StringComparison.Ordinal))
            {
                origin |= place;
            }
        }

        return (origin, true);
    }

    private (ActionOrigins, string)[] Prepare()
    {
        var texts = collect();
        return
        [
            (ActionOrigins.OwnerSpeech, Join(texts.Speech)),
            (ActionOrigins.PastedText, Join(texts.Pasted)),
            (ActionOrigins.EarlierResult, Join(texts.EarlierResults)),
            (ActionOrigins.Remembered, Join(texts.Prompt.Remembered)),
            (ActionOrigins.RememberedPasted, Join(texts.Prompt.RememberedPasted)),
            (ActionOrigins.OwnerDetails, Join(texts.Prompt.OwnerDetails)),
        ];
    }

    private static string Join(IReadOnlyList<string> places)
    {
        var kept = new List<string>();
        var left = ActionRecordLimits.SearchedMaxCharsPerPlace;
        for (var index = places.Count - 1; index >= 0 && left > 0; index--)
        {
            var text = places[index].Length > left ? places[index][..left] : places[index];
            left -= text.Length;
            kept.Add(MemoryQuote.Normalize(text));
        }

        return string.Join(TextSeparator, kept);
    }
}
