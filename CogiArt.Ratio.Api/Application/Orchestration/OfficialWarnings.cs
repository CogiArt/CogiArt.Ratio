// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>A checked list of warnings, empty when the source holds none for the place.</summary>
/// <param name="CheckedUtc">When the source was last checked</param>
/// <param name="TimeZone">The IANA zone the times are shown in</param>
/// <param name="Warnings">The warnings, all of them or none at all</param>
public sealed record OfficialWarnings(DateTimeOffset CheckedUtc, string TimeZone, IReadOnlyList<OfficialWarning> Warnings);
