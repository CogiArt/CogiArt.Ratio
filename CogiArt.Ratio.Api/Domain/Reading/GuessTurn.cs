// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Domain.Reading;

/// <summary>After how long a matter comes back; the names are the ones the model answers with.</summary>
public enum GuessTurn
{
    Quarter = 0,
    HalfYear = 1,
    Year = 2,
    Longer = 3,
}
