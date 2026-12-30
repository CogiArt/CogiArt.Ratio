// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;
using CogiArt.Common.Api.Llm.Providers;
using CogiArt.Ratio.Api.Application.Memory;
using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Application.Reading;
using CogiArt.Ratio.Api.Domain.Constants;

namespace CogiArt.Ratio.Api.Application.Promises;

/// <summary>
/// The call that finds the owner's promises in one message and its answer (<c>{"promises":[{"quote","what","due"}]}</c>), read as
/// measured: one entry of another shape makes the whole answer unreadable; a line whose quote is not in the message is dropped, and
/// so is one whose matter stays too long after the cut; a day before the day the message was sent is no day.
/// </summary>
public static class PromiseFindCall
{
    private const string Shape = "Today is {0:dddd}, {0:" + ResultDate.DayFormat + "}.\n\nMessage:\n{1}";
    private const string PromisesKey = "promises";
    private const string QuoteKey = "quote";
    private const string MatterKey = "what";
    private const string DueKey = "due";
    private const int EntryKeys = 3;
    private const int ShortestQuote = 1;
    private const char WordSeparator = ' ';

    /// <param name="model">Sends one system message and one user message</param>
    /// <param name="llm">The resolved model</param>
    /// <param name="sentUtc">When the message was sent</param>
    /// <param name="zone">The zone the day of sending is read in</param>
    /// <param name="text">The message</param>
    /// <param name="cancellationToken">Ends the call; it then throws</param>
    public static Task<ReadingCallAnswer> AskAsync(
        ReadingModel model, ConfiguredLlm llm, DateTime sentUtc, TimeZoneInfo zone, string text, CancellationToken cancellationToken) =>
        model.AskAsync(
            llm, PromiseInstructions.Find, Question(sentUtc, zone, text), PromiseLimits.MaxOutputTokens, PromiseLimits.TimeoutSeconds,
            cancellationToken);

    /// <param name="sentUtc">When the message was sent; its local day is the "today" of the question</param>
    /// <param name="zone">The zone the day is read in</param>
    /// <param name="text">The message</param>
    public static string Question(DateTime sentUtc, TimeZoneInfo zone, string text) =>
        string.Format(CultureInfo.InvariantCulture, Shape, SentOn(sentUtc, zone), text);

    /// <param name="answer">The model's answer</param>
    /// <param name="sentUtc">When the message was sent</param>
    /// <param name="zone">The zone the day of sending is read in</param>
    /// <param name="text">The message the answer is about</param>
    /// <returns>Null when the answer cannot be read</returns>
    public static PromiseFindAnswer? Read(string? answer, DateTime sentUtc, TimeZoneInfo zone, string text)
    {
        if (ReadingJson.Object(answer) is not { } root || root.EnumerateObject().Count() != 1
            || !root.TryGetProperty(PromisesKey, out var promises) || promises.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        var sentOn = SentOn(sentUtc, zone);
        var speech = MemoryQuote.Normalize(text);
        var lines = new List<PromiseLine>();
        foreach (var element in promises.EnumerateArray())
        {
            if (Entry(element, sentOn) is not { } line)
            {
                return null;
            }

            if (line.Matter.Length <= PromiseLimits.MatterMaxChars && MemoryQuote.Occurs(line.Quote, speech, ShortestQuote))
            {
                lines.Add(line);
            }
        }

        return new PromiseFindAnswer(lines, promises.GetArrayLength());
    }

    private static PromiseLine? Entry(JsonElement element, DateOnly sentOn)
    {
        if (element.ValueKind != JsonValueKind.Object || !ReadingJson.UniqueKeys(element) || element.EnumerateObject().Count() != EntryKeys
            || Text(element, QuoteKey) is not { } quote || Text(element, MatterKey) is not { } matter
            || !element.TryGetProperty(DueKey, out var due))
        {
            return null;
        }

        DateOnly? dueOn = null;
        if (due.ValueKind != JsonValueKind.Null)
        {
            if (!DateOnly.TryParseExact(
                    ReadingJson.Text(due), ResultDate.DayFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var day))
            {
                return null;
            }

            dueOn = day < sentOn ? null : day;
        }

        var words = MemoryQuote.Normalize(matter).Split(WordSeparator).Take(PromiseLimits.MatterMaxWords);
        return new PromiseLine(MemoryQuote.Normalize(quote), string.Join(WordSeparator, words), dueOn);
    }

    private static string? Text(JsonElement element, string key) =>
        element.TryGetProperty(key, out var value) && ReadingJson.Text(value) is { } text && !string.IsNullOrWhiteSpace(text)
            ? text
            : null;

    private static DateOnly SentOn(DateTime sentUtc, TimeZoneInfo zone) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(sentUtc, zone));
}
