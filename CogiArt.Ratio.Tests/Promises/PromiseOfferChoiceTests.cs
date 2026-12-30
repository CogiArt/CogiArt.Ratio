// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.Promises;
using Shouldly;

namespace CogiArt.Ratio.Tests.Promises;

/// <summary>Which line the offer takes: the order, the day limit, the throttle and the local day in two zones.</summary>
[TestFixture]
public class PromiseOfferChoiceTests
{
    private static readonly TimeZoneInfo Zurich = TimeZoneInfo.FindSystemTimeZoneById("Europe/Zurich");
    private static readonly TimeZoneInfo Auckland = TimeZoneInfo.FindSystemTimeZoneById("Pacific/Auckland");
    private static readonly DateTime Now = new(2026, 12, 30, 9, 0, 0, DateTimeKind.Utc);
    private static readonly DateOnly Today = new(2026, 12, 30);

    [Test]
    public void Overdue_and_due_soon_come_first_earliest_first_then_old_ones_oldest_first()
    {
        var far = Line(due: 4, saidAgo: 20);
        var soon = Line(due: 3);
        var overdue = Line(due: -10);
        var young = Line(saidAgo: 3);
        var old = Line(saidAgo: 4);
        var oldest = Line(saidAgo: 9);

        Choose(far, soon, overdue, young, old, oldest).ShouldBe(overdue.Id);
        Choose(far, soon, young, old, oldest).ShouldBe(soon.Id);
        Choose(far, young, old, oldest).ShouldBe(oldest.Id);
        Choose(far, young, old).ShouldBe(old.Id);
        Choose(far, young).ShouldBeNull();
    }

    [Test]
    public void A_line_offered_before_is_never_taken_again()
    {
        var offered = Line(due: 0) with { Offered = true };
        var other = Line(due: 2);

        Choose(Now, Zurich, Now.AddDays(-1), offered.Id, 0, offered, other).ShouldBe(other.Id);
        Choose(Now, Zurich, Now.AddDays(-30), offered.Id, 0, offered).ShouldBeNull();
    }

    [Test]
    public void The_line_of_today_stays_and_no_second_one_follows_when_it_is_gone_or_answered()
    {
        var offered = Line(due: 2) with { Offered = true };
        var urgent = Line(due: -1);

        Choose(Now, Zurich, Now.AddHours(-1), offered.Id, 0, offered, urgent).ShouldBe(offered.Id);
        Choose(Now, Zurich, Now.AddHours(-1), offered.Id, 0, urgent).ShouldBeNull();
        Choose(Now, Zurich, Now.AddHours(-1), offered.Id, 0, offered with { Answered = true }, urgent).ShouldBeNull();
    }

    [TestCase(2, 6, true)]
    [TestCase(3, 6, false)]
    [TestCase(3, 7, true)]
    [TestCase(4, 1, false)]
    public void From_three_no_there_is_one_offer_in_seven_days(int no, int daysSinceLast, bool offers)
    {
        var line = Line(due: 0);

        var chosen = Choose(Now, Zurich, Now.AddDays(-daysSinceLast), Guid.NewGuid(), no, line);

        chosen.ShouldBe(offers ? line.Id : null);
    }

    [Test]
    public void The_day_changes_with_the_local_zone()
    {
        var offered = Line(due: 0) with { Offered = true };
        var other = Line(due: 1);
        var last = new DateTime(2026, 12, 30, 10, 30, 0, DateTimeKind.Utc);
        var now = new DateTime(2026, 12, 30, 11, 30, 0, DateTimeKind.Utc);

        // In Zurich both moments are the 30th; in Auckland the second one is already the 31st.
        Choose(now, Zurich, last, offered.Id, 0, offered, other).ShouldBe(offered.Id);
        Choose(now, Auckland, last, offered.Id, 0, offered, other).ShouldBe(other.Id);
    }

    private static PromiseOfferCandidate Line(int? due = null, int saidAgo = 1) =>
        new(Guid.NewGuid(), due is { } days ? Today.AddDays(days) : null, Now.AddDays(-saidAgo), false, false);

    private static Guid? Choose(params PromiseOfferCandidate[] lines) => Choose(Now, Zurich, null, null, 0, lines);

    private static Guid? Choose(
        DateTime now, TimeZoneInfo zone, DateTime? last, Guid? lastId, int no, params PromiseOfferCandidate[] lines) =>
        PromiseOfferChoice.Choose(now, zone, lines, last, lastId, no);
}
