// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Domain.Constants;

namespace CogiArt.Ratio.Api.Application.Promises;

/// <summary>
/// Which line Ratio offers help with, by code alone. The line offered today stays today's line; once one was offered today there is no
/// second one. Otherwise first a line overdue or due within three days (earliest first), then one without a due day said more than three
/// days ago (oldest first), never one offered before. After three of the last ten answers said no, only one offer in seven days.
/// </summary>
public static class PromiseOfferChoice
{
    /// <param name="nowUtc">Now</param>
    /// <param name="zone">The local zone; days are reckoned in it</param>
    /// <param name="open">The open lines the page shows</param>
    /// <param name="lastOfferUtc">When the last offer was made, or null</param>
    /// <param name="lastOfferId">The line of that offer</param>
    /// <param name="no">How many of the last answers said no</param>
    /// <returns>The line, or null for no offer</returns>
    public static Guid? Choose(
        DateTime nowUtc, TimeZoneInfo zone, IReadOnlyList<PromiseOfferCandidate> open, DateTime? lastOfferUtc, Guid? lastOfferId, int no)
    {
        var today = Day(nowUtc, zone);
        if (lastOfferUtc is { } last)
        {
            var ago = today.DayNumber - Day(last, zone).DayNumber;
            if (ago <= 0)
            {
                return open.FirstOrDefault(line => line.Id == lastOfferId && !line.Answered)?.Id;
            }

            if (no >= PromiseLimits.OfferSlowFromNo && ago < PromiseLimits.OfferSlowDays)
            {
                return null;
            }
        }

        var fresh = open.Where(line => !line.Offered).ToList();
        var due = fresh.Where(line => line.DueOn is { } day && day.DayNumber - today.DayNumber <= PromiseLimits.OfferDueWithinDays)
            .OrderBy(line => line.DueOn).ThenBy(line => line.SaidUtc).ThenBy(line => line.Id);
        var old = fresh.Where(line => line.DueOn is null && today.DayNumber - Day(line.SaidUtc, zone).DayNumber > PromiseLimits.OfferSaidAgoDays)
            .OrderBy(line => line.SaidUtc).ThenBy(line => line.Id);
        return due.Concat(old).FirstOrDefault()?.Id;
    }

    /// <summary>The local day of a moment.</summary>
    public static DateOnly Day(DateTime utc, TimeZoneInfo zone) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), zone));
}
