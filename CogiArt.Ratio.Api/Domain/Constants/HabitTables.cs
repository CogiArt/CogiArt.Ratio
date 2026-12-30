// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Domain.Constants;

/// <summary>The names of the tables of the supposed habits, their indexes and checks.</summary>
public static class HabitTables
{
    public const string Habits = "memory_habits";
    public const string Evidence = "memory_habit_evidence";
    public const string Switches = "memory_habit_switches";
    public const string HabitsOwnerIndex = "ix_memory_habits_owner_id_state";
    public const string EvidenceRunIndex = "ix_memory_habit_evidence_run_id";
    public const string DeclinedIsBareCheck = "ck_memory_habits_declined_is_bare";
    public const string ShownHasSentenceCheck = "ck_memory_habits_shown_has_sentence";
}
