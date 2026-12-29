// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Tests.Reading;

/// <summary>The real time moved forward, so days can pass between two readings; its local zone is UTC.</summary>
internal sealed class ShiftedClock : TimeProvider
{
    private TimeSpan _shift;

    public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;

    public override DateTimeOffset GetUtcNow() => base.GetUtcNow() + _shift;

    /// <summary>Moves to 00:30 of the day so many days ahead.</summary>
    internal void MoveToNight(int daysAhead) =>
        _shift = DateTime.UtcNow.Date.AddDays(daysAhead).AddMinutes(30) - DateTime.UtcNow;
}
