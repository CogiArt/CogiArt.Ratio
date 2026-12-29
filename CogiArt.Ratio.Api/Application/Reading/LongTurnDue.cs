// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Domain.Constants;

namespace CogiArt.Ratio.Api.Application.Reading;

/// <summary>
/// When the reading for long turns may start. It is due when there is something to read, seven days have passed since the last reading
/// that sent anything and the last try that sent nothing was not on the same local day. A due reading starts at night, from 00:00 and before 01:45 local
/// time, so that it is
/// over before 02:30; never from 01:45 until 06:00 (backups); at any other time of day only when it has been due for more than 24
/// hours, because Ratio also runs on a PC that is off at night.
/// </summary>
public static class LongTurnDue
{
    /// <param name="nowUtc">Now</param>
    /// <param name="zone">The local zone of the machine</param>
    /// <param name="history">What is unread and when the last tries were</param>
    public static bool MayStart(DateTime nowUtc, TimeZoneInfo zone, LongTurnHistory history)
    {
        if (history.UnreadSinceUtc is not { } due)
        {
            return false;
        }

        due = Later(due, history.LastUnsentUtc is { } unsent ? NextLocalDay(unsent, zone) : null);
        due = Later(due, history.LastSentUtc?.AddDays(ReadingLimits.DaysBetweenReadings));
        if (nowUtc < due)
        {
            return false;
        }

        var timeOfDay = TimeZoneInfo.ConvertTimeFromUtc(nowUtc, zone).TimeOfDay;
        if (timeOfDay < TimeSpan.FromMinutes(ReadingLimits.NightStartsBeforeMinute))
        {
            return true;
        }

        return timeOfDay >= TimeSpan.FromMinutes(ReadingLimits.BackupsEndMinute)
            && nowUtc - due > TimeSpan.FromHours(ReadingLimits.OverdueHours);
    }

    /// <summary>The start of the local day after the one of the given time; where midnight is skipped, one hour later.</summary>
    private static DateTime NextLocalDay(DateTime utc, TimeZoneInfo zone)
    {
        var midnight = DateTime.SpecifyKind(TimeZoneInfo.ConvertTimeFromUtc(utc, zone).Date.AddDays(1), DateTimeKind.Unspecified);
        return TimeZoneInfo.ConvertTimeToUtc(zone.IsInvalidTime(midnight) ? midnight.AddHours(1) : midnight, zone);
    }

    private static DateTime Later(DateTime first, DateTime? second) => second > first ? second.Value : first;
}
