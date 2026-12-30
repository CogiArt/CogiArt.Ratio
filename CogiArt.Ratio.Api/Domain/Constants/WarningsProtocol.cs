// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Domain.Constants;

/// <summary>
/// The contract of the warnings of Visus: the statuses of its answer, the source it names and the names of its fields.
/// </summary>
public static class WarningsProtocol
{
    public const string StatusLoading = "loading";
    public const string StatusNoPlace = "noPlace";
    public const string StatusUnknownPlace = "unknownPlace";
    public const string StatusUnavailable = "unavailable";
    public const string Source = "MeteoSchweiz via MeteoAlarm";

    public const string SourceKey = "source";
    public const string CheckedKey = "checkedUtc";
    public const string TimeZoneKey = "timeZone";
    public const string WarningsKey = "warnings";
    public const string SentKey = "sentUtc";
    public const string OnsetKey = "onsetUtc";
    public const string ExpiresKey = "expiresUtc";
    public const string PossibleKey = "possible";
    public const string LevelKey = "level";
    public const string ColourKey = "colour";
    public const string RegionKey = "region";
    public const string AltitudeKey = "altitudeM";
    public const string CeilingKey = "ceilingM";
    public const string TextsKey = "texts";
    public const string EventKey = "event";
    public const string DescriptionKey = "description";
}
