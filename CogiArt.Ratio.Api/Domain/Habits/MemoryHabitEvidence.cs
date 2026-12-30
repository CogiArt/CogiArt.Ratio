// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Domain.Habits;

/// <summary>
/// One message a supposed habit rests on (table <c>memory_habit_evidence</c>): the run and its conversation, never a word of it. It
/// falls with the run.
/// </summary>
public sealed class MemoryHabitEvidence
{
    public Guid HabitId { get; set; }

    public Guid RunId { get; set; }

    public Guid ConversationId { get; set; }
}
