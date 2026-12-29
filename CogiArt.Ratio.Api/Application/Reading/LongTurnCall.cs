// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;
using CogiArt.Ratio.Api.Application.Memory;
using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Api.Domain.Reading;

namespace CogiArt.Ratio.Api.Application.Reading;

/// <summary>
/// The first call of the reading: one line per message (<c>m001 | text</c>) and its strict answer
/// (<c>{"matters":[{"message","matter","turn"}]}</c>). Another root is a malformed answer; an entry with an unknown message number, an
/// empty or too long matter, an unknown turn or other keys is thrown away alone.
/// </summary>
public static class LongTurnCall
{
    private const string MattersKey = "matters";
    private const string MessageKey = "message";
    private const string MatterKey = "matter";
    private const string TurnKey = "turn";
    private const string IdFormat = "m{0:000}";
    private const string LineFormat = "{0} | {1}";
    private const int EntryKeys = 3;

    /// <param name="messages">The messages of this call</param>
    public static string Question(IReadOnlyList<ReadingMessage> messages) =>
        string.Join('\n', messages.Select((message, index) => string.Format(CultureInfo.InvariantCulture, LineFormat, Id(index), message.Text)));

    /// <param name="answer">The model's answer</param>
    /// <param name="messages">The texts of the messages of the call, in its order</param>
    /// <returns>Null when the answer is malformed</returns>
    public static LongTurnAnswer? Read(string? answer, IReadOnlyList<string> messages)
    {
        if (ReadingJson.Object(answer) is not { } root || root.EnumerateObject().Count() != 1
            || !root.TryGetProperty(MattersKey, out var matters) || matters.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        var ids = Enumerable.Range(0, messages.Count).ToDictionary(Id, index => index, StringComparer.Ordinal);
        var parsed = matters.EnumerateArray().Select(element => Entry(element, ids, messages)).OfType<LongTurnMatter>().ToList();
        return new LongTurnAnswer(parsed, matters.GetArrayLength());
    }

    private static LongTurnMatter? Entry(JsonElement element, IReadOnlyDictionary<string, int> ids, IReadOnlyList<string> messages)
    {
        if (element.ValueKind != JsonValueKind.Object || !ReadingJson.UniqueKeys(element) || element.EnumerateObject().Count() != EntryKeys
            || Text(element, MessageKey) is not { } id || !ids.TryGetValue(id, out var index)
            || Text(element, MatterKey) is not { } matter || Text(element, TurnKey) is not { } turn
            || !Enum.GetNames<GuessTurn>().Contains(turn, StringComparer.Ordinal))
        {
            return null;
        }

        var line = MemoryQuote.Normalize(matter);
        return line.Length is 0 or > ReadingLimits.MatterMaxChars
            || line.Split(' ').Length > ReadingLimits.MatterMaxWords
            || Bare(line) == Bare(messages[index])
                ? null
                : new LongTurnMatter(index, line, Enum.Parse<GuessTurn>(turn));
    }

    /// <summary>The text as compared for a repeat: without the punctuation and spaces at its edges.</summary>
    private static string Bare(string text)
    {
        var key = MemoryQuote.DuplicateKey(text);
        var start = 0;
        var end = key.Length;
        while (start < end && IsEdge(key[start]))
        {
            start++;
        }

        while (end > start && IsEdge(key[end - 1]))
        {
            end--;
        }

        return key[start..end];
    }

    private static bool IsEdge(char character) => char.IsPunctuation(character) || char.IsWhiteSpace(character);

    private static string? Text(JsonElement element, string key) =>
        element.TryGetProperty(key, out var value) ? ReadingJson.Text(value) : null;

    private static string Id(int index) => string.Format(CultureInfo.InvariantCulture, IdFormat, index + 1);
}
