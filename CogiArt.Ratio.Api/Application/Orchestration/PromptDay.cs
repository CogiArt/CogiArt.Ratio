// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// Writes the day of an instant in a time zone for the model: weekday, date (also as ISO date) and the zone, in English. No clock
/// time, so the text is the same for the whole day. It never reads the present time itself.
/// </summary>
public static class PromptDay
{
    private const string Format = "{0:dddd, d MMMM yyyy} ({0:" + ResultDate.DayFormat + "}), time zone {1}";

    /// <param name="instant">The instant whose day is meant</param>
    /// <param name="zone">The time zone the day is read in; written with its IANA id when the platform knows one</param>
    public static string Of(DateTimeOffset instant, TimeZoneInfo zone) => string.Format(
        CultureInfo.InvariantCulture, Format, TimeZoneInfo.ConvertTime(instant, zone), IdOf(zone));

    private static string IdOf(TimeZoneInfo zone) =>
        !zone.HasIanaId && TimeZoneInfo.TryConvertWindowsIdToIanaId(zone.Id, out var iana) ? iana : zone.Id;
}
