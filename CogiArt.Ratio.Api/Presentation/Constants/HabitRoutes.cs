// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Presentation.Constants;

/// <summary>The owner's routes of the supposed habits, all below the memory page's.</summary>
public static class HabitRoutes
{
    public const string State = "api/memory/habits";
    public const string On = "api/memory/habits/on";
    public const string Off = "api/memory/habits/off";
    public const string Yes = "api/memory/habits/{habitId:guid}/yes";
    public const string No = "api/memory/habits/{habitId:guid}/no";
}
