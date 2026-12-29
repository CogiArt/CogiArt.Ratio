// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Reading;

/// <summary>What decides whether the reading for long turns is due.</summary>
/// <param name="UnreadSinceUtc">When the oldest usable message not yet read was sent; null when there is none</param>
/// <param name="LastUnsentUtc">The last try that sent nothing (busy, no model); null when there was none</param>
/// <param name="LastSentUtc">The start of the last reading that sent at least one call, whatever its outcome; null when there was none</param>
public sealed record LongTurnHistory(DateTime? UnreadSinceUtc, DateTime? LastUnsentUtc, DateTime? LastSentUtc);
