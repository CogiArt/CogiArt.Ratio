// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using CogiArt.Ratio.Api.Application.Reading;
using Shouldly;

namespace CogiArt.Ratio.Tests.Reading;

/// <summary>The borders of the night, the missed night, the spacing of tries and the two changes of summer time.</summary>
[TestFixture]
public class LongTurnDueTests
{
    private static readonly TimeZoneInfo Zurich = TimeZoneInfo.FindSystemTimeZoneById("Europe/Zurich");

    [TestCase("2026-12-10T00:00:00", true)]
    [TestCase("2026-12-10T01:44:59", true)]
    [TestCase("2026-12-10T01:45:00", false)]
    [TestCase("2026-12-10T05:59:59", false)]
    [TestCase("2026-12-10T06:00:00", false)]
    [TestCase("2026-12-10T22:59:59", false)]
    public void A_freshly_due_reading_starts_only_at_night(string now, bool starts) =>
        LongTurnDue.MayStart(Utc(now), TimeZoneInfo.Utc, new LongTurnHistory(Utc("2026-12-09T23:00:00"), null, null))
            .ShouldBe(starts);

    [TestCase("2026-12-10T06:00:00", true)]
    [TestCase("2026-12-10T15:00:00", true)]
    [TestCase("2026-12-10T01:45:00", false)]
    [TestCase("2026-12-10T05:59:59", false)]
    public void After_a_missed_night_any_time_but_the_backup_hours_is_fine(string now, bool starts) =>
        LongTurnDue.MayStart(Utc(now), TimeZoneInfo.Utc, new LongTurnHistory(Utc("2026-12-08T00:00:00"), null, null))
            .ShouldBe(starts);

    [Test]
    public void It_takes_more_than_24_hours_to_count_as_missed()
    {
        var history = new LongTurnHistory(Utc("2026-12-09T12:00:00"), null, null);

        LongTurnDue.MayStart(Utc("2026-12-10T12:00:00"), TimeZoneInfo.Utc, history).ShouldBeFalse();
        LongTurnDue.MayStart(Utc("2026-12-10T12:00:01"), TimeZoneInfo.Utc, history).ShouldBeTrue();
    }

    [Test]
    public void Nothing_unread_is_never_due() =>
        LongTurnDue.MayStart(Utc("2026-12-10T00:30:00"), TimeZoneInfo.Utc, new LongTurnHistory(null, null, null)).ShouldBeFalse();

    [TestCase("2026-12-09T00:30:00", null, "2026-12-09T01:40:00", false)]
    [TestCase("2026-12-09T00:30:00", null, "2026-12-10T00:29:59", true)]
    [TestCase("2026-12-09T00:30:00", null, "2026-12-10T00:30:00", true)]
    [TestCase("2026-12-03T00:30:00", "2026-12-03T00:30:00", "2026-12-10T00:29:59", false)]
    [TestCase("2026-12-03T00:30:00", "2026-12-03T00:30:00", "2026-12-10T00:30:00", true)]
    public void The_next_local_day_after_a_try_that_sent_nothing_and_seven_days_after_a_reading_that_sent(
        string attempt, string? completed, string now, bool starts) =>
        LongTurnDue.MayStart(
                Utc(now), TimeZoneInfo.Utc,
                new LongTurnHistory(Utc("2026-12-01T00:00:00"), Utc(attempt), completed is null ? null : Utc(completed)))
            .ShouldBe(starts);

    [TestCase("2026-10-24T23:50:00", false, TestName = "01:50 before the clocks go back")]
    [TestCase("2026-10-25T23:50:00", true, TestName = "00:50 after the clocks went back")]
    [TestCase("2027-03-27T00:30:00", true, TestName = "01:30 before the clocks go forward")]
    [TestCase("2027-03-29T00:30:00", false, TestName = "02:30 after the clocks went forward")]
    [TestCase("2027-03-28T00:50:00", false, TestName = "01:50 in the night of the change forward")]
    [TestCase("2027-03-28T01:00:00", false, TestName = "03:00 in the night of the change forward")]
    [TestCase("2026-10-25T00:30:00", false, TestName = "first 02:30 in the night of the change back")]
    [TestCase("2026-10-25T01:30:00", false, TestName = "second 02:30 in the night of the change back")]
    public void The_night_follows_the_local_clock_through_summer_time(string now, bool starts) =>
        LongTurnDue.MayStart(Utc(now), Zurich, new LongTurnHistory(Utc(now).AddHours(-2), null, null)).ShouldBe(starts);

    private static DateTime Utc(string text) =>
        DateTime.Parse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal);
}
