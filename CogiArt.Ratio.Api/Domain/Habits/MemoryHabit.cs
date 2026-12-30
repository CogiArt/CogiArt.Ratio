// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Domain.Memory;

namespace CogiArt.Ratio.Api.Domain.Habits;

/// <summary>
/// One supposed habit (table <c>memory_habits</c>). It has no effect: no prompt, selection, search or pass reads it. The English
/// sentence comes from the model; the sentence of the card is its version in the owner's language, written when it is first shown. A
/// declined one keeps the English sentence alone, for a time.
/// </summary>
public sealed class MemoryHabit
{
    public Guid Id { get; set; }

    public int OwnerId { get; set; }

    public string Sentence { get; set; } = string.Empty;

    public string? ShownSentence { get; set; }

    /// <summary>The proposed kind, or null when the owner has to choose.</summary>
    public MemoryKind? Kind { get; set; }

    public List<string> Keywords { get; set; } = [];

    public HabitState State { get; set; }

    public DateTime FoundUtc { get; set; }

    /// <summary>How many readings in a row had all its evidence before them and did not name it.</summary>
    public int Missed { get; set; }

    public DateTime? ShownUtc { get; set; }

    public DateTime? DeclinedUtc { get; set; }
}
