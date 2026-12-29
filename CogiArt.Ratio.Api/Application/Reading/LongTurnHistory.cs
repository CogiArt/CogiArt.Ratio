// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Reading;

/// <summary>What decides whether the reading for long turns is due.</summary>
/// <param name="UnreadSinceUtc">When the oldest usable message not yet read was sent; null when there is none</param>
/// <param name="LastAttemptUtc">The last try, completed or not; null when there was none</param>
/// <param name="LastCompletedUtc">The start of the last completed reading; null when there was none</param>
public sealed record LongTurnHistory(DateTime? UnreadSinceUtc, DateTime? LastAttemptUtc, DateTime? LastCompletedUtc);
