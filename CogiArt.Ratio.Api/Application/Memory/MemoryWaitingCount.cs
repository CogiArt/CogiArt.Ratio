// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Memory;

/// <summary>
/// How many suggestions wait for the owner's decision: the number alone, no text of the memory.
/// </summary>
/// <param name="Count">The waiting candidates of the owner, the ones the memory page lists as waiting</param>
/// <param name="Guesses">The guesses of the weekly reading that are shown</param>
/// <param name="Habits">The supposed habits that are shown</param>
public sealed record MemoryWaitingCount(int Count, int Guesses = 0, int Habits = 0);
