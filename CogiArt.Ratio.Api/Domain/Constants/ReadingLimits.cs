// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Domain.Constants;

/// <summary>
/// The caps and periods of the weekly reading: a usable message's length, the messages per call and the calls, the time and output
/// caps as measured, the candidates that get the second question and the entries sent with it, the matter's length, the guesses shown
/// per period, and how long records and declined guesses are kept.
/// </summary>
public static class ReadingLimits
{
    public const int MessageMaxChars = 1_500;
    public const int MessagesPerCall = 40;
    public const int CallsPerReading = 3;
    public const int LongTurnTimeoutSeconds = 300;
    public const int LongTurnMaxOutputTokens = 8_000;
    public const int SecondTimeoutSeconds = 120;
    public const int SecondMaxOutputTokens = 3_000;
    public const int CandidatesPerReading = 10;
    public const int EntriesMax = 100;
    public const int MatterMaxChars = 200;
    public const int ShownPerPeriod = 2;
    public const int ShownPeriodDays = 7;
    public const int DaysBetweenReadings = 7;
    public const int DaysBetweenAttempts = 1;
    public const int DeclinedMinDays = 92;
    public const int RecordKeptDays = 400;
    public const int NightStartsBeforeMinute = 105;
    public const int BackupsEndMinute = 360;
    public const int OverdueHours = 24;
    public const int FirstLookMinutes = 5;
    public const int LookIntervalMinutes = 60;
    public const int TurnMaxLength = 20;
}
