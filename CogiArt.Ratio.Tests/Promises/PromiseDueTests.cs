// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using CogiArt.Ratio.Api.Application.Promises;
using Shouldly;

namespace CogiArt.Ratio.Tests.Promises;

/// <summary>The borders of the morning, once a day and the two changes of summer time.</summary>
[TestFixture]
public class PromiseDueTests
{
    private static readonly TimeZoneInfo Zurich = TimeZoneInfo.FindSystemTimeZoneById("Europe/Zurich");

    [TestCase("2026-12-10T05:59:59", false, TestName = "06:59 local")]
    [TestCase("2026-12-10T06:00:00", true, TestName = "07:00 local")]
    [TestCase("2026-12-10T10:59:59", true, TestName = "11:59 local")]
    [TestCase("2026-12-10T11:00:00", false, TestName = "12:00 local")]
    [TestCase("2027-03-28T04:59:59", false, TestName = "06:59 after the clocks went forward")]
    [TestCase("2027-03-28T05:00:00", true, TestName = "07:00 after the clocks went forward")]
    [TestCase("2027-03-28T10:00:00", false, TestName = "12:00 after the clocks went forward")]
    [TestCase("2026-10-25T05:59:59", false, TestName = "06:59 after the clocks went back")]
    [TestCase("2026-10-25T06:00:00", true, TestName = "07:00 after the clocks went back")]
    public void A_round_starts_from_seven_and_before_twelve_local_time(string now, bool starts) =>
        PromiseDue.MayStart(Utc(now), Zurich, null, true).ShouldBe(starts);

    [TestCase("2026-12-10T06:00:00", false)]
    [TestCase("2026-12-09T23:30:00", false, TestName = "00:30 of the same local day, the day before in UTC")]
    [TestCase("2026-12-09T22:59:59", true)]
    [TestCase("2026-12-09T06:00:00", true)]
    public void One_round_on_a_local_day(string lastRound, bool starts) =>
        PromiseDue.MayStart(Utc("2026-12-10T08:00:00"), Zurich, Utc(lastRound), true).ShouldBe(starts);

    [Test]
    public void Without_new_messages_nothing_starts() =>
        PromiseDue.MayStart(Utc("2026-12-10T08:00:00"), Zurich, null, false).ShouldBeFalse();

    private static DateTime Utc(string value) =>
        DateTime.Parse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal);
}
