// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Domain.Habits;

/// <summary>A supposed habit waits for the owner's answer, or was declined and only blocks its own return.</summary>
public enum HabitState
{
    Waiting,
    Declined,
}
