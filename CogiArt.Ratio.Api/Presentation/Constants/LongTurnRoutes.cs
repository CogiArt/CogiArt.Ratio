// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Presentation.Constants;

/// <summary>The owner's routes of the weekly reading, all below the memory page's.</summary>
public static class LongTurnRoutes
{
    public const string State = "api/memory/long-turns";
    public const string On = "api/memory/long-turns/on";
    public const string Off = "api/memory/long-turns/off";
    public const string Guesses = "api/memory/long-turns/guesses";
    public const string Yes = "api/memory/long-turns/guesses/{guessId:guid}/yes";
    public const string No = "api/memory/long-turns/guesses/{guessId:guid}/no";
    public const int FirstMonth = 1;
    public const int LastMonth = 12;
}
