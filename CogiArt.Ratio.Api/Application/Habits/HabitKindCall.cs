// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;
using CogiArt.Ratio.Api.Application.Memory;
using CogiArt.Ratio.Api.Application.Reading;
using CogiArt.Ratio.Api.Domain.Memory;

namespace CogiArt.Ratio.Api.Application.Habits;

/// <summary>The question for the kind and the keywords of a habit, in the measured shape, and its answer; anything unclear is left to the owner.</summary>
public static class HabitKindCall
{
    private const string Shape = "Sentence: {0}\n\nMessages:\n{1}";
    private const string KindKey = "kind";
    private const string KeywordsKey = "keywords";
    private const string ProjectWord = "Project";
    private const string PreferenceWord = "Preference";
    private const int RootKeys = 2;

    public static string Question(FoundHabit habit) =>
        string.Format(
            CultureInfo.InvariantCulture, Shape, habit.Sentence, SecondQuestionCall.Numbered(habit.Messages.Select(message => message.Text)));

    /// <param name="answer">The model's answer</param>
    public static HabitKindAnswer Read(string? answer)
    {
        if (ReadingJson.Object(answer) is not { } root || root.EnumerateObject().Count() != RootKeys
            || !root.TryGetProperty(KindKey, out var kind) || !root.TryGetProperty(KeywordsKey, out var keywords)
            || keywords.ValueKind != JsonValueKind.Array)
        {
            return HabitKindAnswer.Unclear;
        }

        var cleaned = MemoryKeywords.Clean(keywords.EnumerateArray().Select(ReadingJson.Text));
        return ReadingJson.Text(kind) switch
        {
            PreferenceWord => new HabitKindAnswer(MemoryKind.Preference, []),
            ProjectWord when cleaned.Count > 0 => new HabitKindAnswer(MemoryKind.Project, cleaned),
            _ => HabitKindAnswer.Unclear,
        };
    }
}
