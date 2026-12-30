// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;
using CogiArt.Ratio.Api.Application.Memory;
using CogiArt.Ratio.Api.Application.Reading;
using CogiArt.Ratio.Api.Domain.Constants;

namespace CogiArt.Ratio.Api.Application.Habits;

/// <summary>
/// The search for habits in the measured shape, one line per message, and its answer
/// (<c>{"habits":[{"rule","point","messages"}]}</c>). An answer of another shape is malformed as a whole; a habit with an unknown
/// message number, too little evidence or too long a sentence is thrown away alone.
/// </summary>
public static class HabitFindCall
{
    private const string LineFormat = "{0} | day {1} | conversation {2} | {3}";
    private const string MessageIdFormat = "m{0:000}";
    private const string ConversationIdFormat = "c{0:000}";
    private const string HabitsKey = "habits";
    private const string RuleKey = "rule";
    private const string MessagesKey = "messages";

    /// <param name="messages">The messages, oldest first</param>
    /// <param name="zone">The zone the days are reckoned in; the day of the oldest message is day 1</param>
    public static string Question(IReadOnlyList<ReadingMessage> messages, TimeZoneInfo zone)
    {
        var conversations = messages.Select(message => message.ConversationId).Distinct()
            .Select((id, index) => (id, index)).ToDictionary(entry => entry.id, entry => entry.index);
        return string.Join('\n', messages.Select((message, index) => string.Format(
            CultureInfo.InvariantCulture, LineFormat, Id(MessageIdFormat, index), (Day(message, zone) - Day(messages[0], zone)).Days + 1,
            Id(ConversationIdFormat, conversations[message.ConversationId]), message.Text)));
    }

    /// <param name="answer">The model's answer</param>
    /// <param name="messages">The messages of the question, in its order</param>
    /// <returns>Null when the answer is malformed</returns>
    public static FoundHabits? Read(string? answer, IReadOnlyList<ReadingMessage> messages)
    {
        if (ReadingJson.Object(answer) is not { } root || root.EnumerateObject().Count() != 1
            || !root.TryGetProperty(HabitsKey, out var habits) || habits.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        var byId = messages.Select((message, index) => (message, index))
            .ToDictionary(entry => Id(MessageIdFormat, entry.index), entry => entry.message, StringComparer.Ordinal);
        var found = new List<FoundHabit>();
        foreach (var element in habits.EnumerateArray())
        {
            if (element.ValueKind != JsonValueKind.Object || !ReadingJson.UniqueKeys(element)
                || !element.TryGetProperty(RuleKey, out var rule) || ReadingJson.Text(rule) is not { } sentence
                || !element.TryGetProperty(MessagesKey, out var ids) || ids.ValueKind != JsonValueKind.Array)
            {
                return null;
            }

            var named = ids.EnumerateArray().Select(ReadingJson.Text).Distinct().ToList();
            var line = MemoryQuote.Normalize(sentence);
            if (line.Length is 0 or > HabitLimits.SentenceMaxChars || named.Any(id => id is null || !byId.ContainsKey(id)))
            {
                continue;
            }

            var messagesNamed = named.Select(id => byId[id!]).ToList();
            var evidence = HabitMessages.Evidence(messagesNamed);
            if (HabitMessages.AreEnough(evidence))
            {
                found.Add(new FoundHabit(line, evidence, messagesNamed.Select(message => message.RunId).ToHashSet()));
            }
        }

        return new FoundHabits(found, habits.GetArrayLength());
    }

    private static DateTime Day(ReadingMessage message, TimeZoneInfo zone) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(message.SentUtc, DateTimeKind.Utc), zone).Date;

    private static string Id(string format, int index) => string.Format(CultureInfo.InvariantCulture, format, index + 1);
}
