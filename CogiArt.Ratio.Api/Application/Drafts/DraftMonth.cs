// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Drafts;

/// <summary>How many drafts of one month were written through Ratio, and how many of these orders were changed through Ratio, out of the conversations still kept.</summary>
/// <param name="Year">The year on the clock of this computer</param>
/// <param name="Month">The month, 1 to 12</param>
/// <param name="Written">Orders whose first draft was written in that month</param>
/// <param name="Revised">Those of them changed through Ratio at any time since</param>
public sealed record DraftMonth(int Year, int Month, int Written, int Revised);
