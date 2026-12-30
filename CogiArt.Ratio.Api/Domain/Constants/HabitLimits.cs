// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Domain.Constants;

/// <summary>
/// The caps of the weekly reading for habits: what one reading sends (the largest amounts measured; divided after one
/// that did not finish), the output and time caps of its
/// calls (the search as measured), the evidence a habit begins with, keeps and falls below, how often the guard is asked, how many one
/// reading adds and shows, when the reading stops itself and how long one reading may ask on.
/// </summary>
public static class HabitLimits
{
    public const int MessagesMaxChars = 32_000;
    public const int MessagesMax = 310;
    public const int RetryDivisor = 2;
    public const int NewMessagesToRead = 20;
    public const int FindMaxOutputTokens = 16_000;
    public const int FindTimeoutSeconds = 300;
    public const int CheckMaxOutputTokens = 4_000;
    public const int CheckTimeoutSeconds = 120;
    public const int SentenceMaxChars = MemoryLimits.ItemMaxChars;
    public const int EvidenceToBegin = 3;
    public const int EvidenceToStay = 2;
    public const int EvidenceShared = 2;
    public const int EvidenceMax = 8;
    public const int NewPerReading = 10;
    public const int ShownPerReading = 2;
    public const int GuardAsks = 3;
    public const int MissedToFall = 2;
    public const int AnswersCounted = 10;
    public const int HaltFromWrong = 4;
    public const int ReadingMaxMinutes = 25;
    public const int FirstLookMinutes = 35;
    public const int LookIntervalMinutes = 60;

    /// <summary>The only model the search was tried with; the page names it.</summary>
    public const string MeasuredModel = "qwen4-max";
}
