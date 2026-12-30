// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Domain.Habits;

/// <summary>
/// The owner's consent to the weekly reading for habits and to nothing else (table <c>memory_habit_switches</c>): on since
/// <see cref="SinceUtc"/>, off when it is null or there is no row. It also holds the numbers of the last reading and the owner's
/// last answers without their content.
/// </summary>
public sealed class MemoryHabitSwitch
{
    public int OwnerId { get; set; }

    public DateTime? SinceUtc { get; set; }

    /// <summary>The creation time of the owner row that gave the consent; with another or no owner row the switch is off.</summary>
    public DateTime? OwnerCreatedUtc { get; set; }

    /// <summary>When the reading stopped itself after the owner's answers, or null.</summary>
    public DateTime? StoppedUtc { get; set; }

    /// <summary>The start of the last reading that sent something, whatever became of it.</summary>
    public DateTime? LastRoundUtc { get; set; }

    /// <summary>The start of the last reading that came to its end.</summary>
    public DateTime? LastCompletedUtc { get; set; }

    public int LastMessages { get; set; }

    /// <summary>Usable messages the last reading had no room for.</summary>
    public int LastLeftOut { get; set; }

    public int LastNamed { get; set; }

    /// <summary>Named habits of the last reading that were not kept.</summary>
    public int LastNotKept { get; set; }

    /// <summary>The owner's last answers, oldest first: true when the answer was that the habit is not right.</summary>
    public List<bool> WrongAnswers { get; set; } = [];
}
