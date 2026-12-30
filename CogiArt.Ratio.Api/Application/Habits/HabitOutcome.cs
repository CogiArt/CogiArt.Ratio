// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Habits;

/// <summary>What the owner's no came to; Halted means that the reading switched itself off with it.</summary>
public enum HabitOutcome
{
    NotFound,
    Declined,
    Halted,
}
