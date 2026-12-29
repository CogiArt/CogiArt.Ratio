// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Domain.Constants;

/// <summary>The names of the tables of the weekly reading and their indexes.</summary>
public static class ReadingTables
{
    public const string Guesses = "memory_guesses";
    public const string Evidence = "memory_guess_evidence";
    public const string Readings = "memory_readings";
    public const string LongTurnSwitches = "memory_long_turn_switches";
    public const string GuessesOwnerStateIndex = "ix_memory_guesses_owner_id_state";
    public const string EvidenceRunIndex = "ix_memory_guess_evidence_run_id";
    public const string ReadingsOwnerStartedIndex = "ix_memory_readings_owner_id_started_utc";
}
