// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.Reading;
using CogiArt.Ratio.Api.Domain.Constants;

namespace CogiArt.Ratio.Api.Application.Habits;

/// <summary>What a reading sends of the kept messages, and which of the named ones a habit rests on.</summary>
public static class HabitMessages
{
    /// <param name="newestFirst">All usable messages, newest first</param>
    /// <returns>The newest ones that fit, oldest first: the order that was measured</returns>
    public static IReadOnlyList<ReadingMessage> Fitting(IReadOnlyList<ReadingMessage> newestFirst)
    {
        var characters = 0;
        return newestFirst.Take(HabitLimits.MessagesMax).TakeWhile(message => (characters += message.Text.Length) <= HabitLimits.MessagesMaxChars).Reverse().ToList();
    }

    /// <summary>At most <see cref="HabitLimits.EvidenceMax"/> messages, the newest of every conversation before a second one of any.</summary>
    public static IReadOnlyList<ReadingMessage> Evidence(IEnumerable<ReadingMessage> named) =>
        named
            .GroupBy(message => message.ConversationId)
            .SelectMany(conversation => conversation.OrderByDescending(message => message.SentUtc).Select((message, place) => (message, place)))
            .OrderBy(entry => entry.place).ThenByDescending(entry => entry.message.SentUtc)
            .Take(HabitLimits.EvidenceMax)
            .Select(entry => entry.message)
            .OrderBy(message => message.SentUtc)
            .ToList();

    /// <summary>Whether the messages are enough for a habit to begin: three of them from three conversations.</summary>
    public static bool AreEnough(IReadOnlyCollection<ReadingMessage> messages) =>
        messages.Select(message => message.ConversationId).Distinct().Count() >= HabitLimits.EvidenceToBegin;
}
