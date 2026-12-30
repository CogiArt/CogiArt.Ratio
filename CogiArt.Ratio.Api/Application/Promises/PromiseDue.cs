// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Domain.Constants;

namespace CogiArt.Ratio.Api.Application.Promises;

/// <summary>
/// When a round of the promises may start: from 07:00 and before 12:00 local time, when no round started on this local day yet and
/// there are new usable messages.
/// </summary>
public static class PromiseDue
{
    /// <param name="nowUtc">Now</param>
    /// <param name="zone">The local zone of the machine</param>
    /// <param name="lastRoundUtc">When the last round started, or null</param>
    /// <param name="hasNewMessages">Whether there is a usable message not read yet</param>
    public static bool MayStart(DateTime nowUtc, TimeZoneInfo zone, DateTime? lastRoundUtc, bool hasNewMessages)
    {
        var now = TimeZoneInfo.ConvertTimeFromUtc(nowUtc, zone);
        return hasNewMessages
            && now.Hour >= PromiseLimits.DueFromHour && now.Hour < PromiseLimits.DueBeforeHour
            && (lastRoundUtc is not { } last || TimeZoneInfo.ConvertTimeFromUtc(last, zone).Date != now.Date);
    }
}
