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

    /// <summary>Only stops an outlier; the most seen in one message in the measurement was 5 (494 messages).</summary>
    public const int LinesPerMessage = 10;

    public const int DueFromHour = 7;
    public const int DueBeforeHour = 12;
    public const int MessagesPerRound = 40;
    public const int SilentCallsToEndRound = 3;
    public const int MaxTries = 2;
    public const int CounterRows = 10;
    public const int HintFromWrong = 3;
    public const int HaltFromWrong = 5;
    public const int EndedRowsKept = 10;
    public const int FirstLookMinutes = 5;
    public const int LookIntervalMinutes = 60;
    public const int EndMaxLength = 20;

    public const int OfferDueWithinDays = 3;
    public const int OfferSaidAgoDays = 3;
    public const int OfferSlowFromNo = 3;
    public const int OfferHaltFromNo = 5;
    public const int OfferSlowDays = 7;
    public const int OfferAnswerMaxLength = 3;

    /// <summary>The only model the search was tried with; the page names it.</summary>
    public const string MeasuredModel = "qwen4-max";
}
