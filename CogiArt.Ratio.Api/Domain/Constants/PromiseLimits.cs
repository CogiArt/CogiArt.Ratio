// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Domain.Constants;

/// <summary>
/// The caps of the promises: the output and time caps of one call as measured, the length of a matter, how often the guard is asked
/// about one line, and the local hours in which a round may start (from the first, before the second).
/// </summary>
public static class PromiseLimits
{
    public const int MaxOutputTokens = 4_000;
    public const int TimeoutSeconds = 120;
    public const int MatterMaxWords = 10;
    public const int MatterMaxChars = 200;
    public const int GuardAsks = 3;
    public const int DueFromHour = 7;
    public const int DueBeforeHour = 12;
}
