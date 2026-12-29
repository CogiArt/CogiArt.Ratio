// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Reading;

/// <summary>The weekly reading as the memory page shows it.</summary>
/// <param name="Enabled">The switch</param>
/// <param name="SinceUtc">Since when it is on, or null</param>
/// <param name="LastReading">The last reading, or null</param>
/// <param name="Receiver">The model the messages go to, or null when none is set up</param>
/// <param name="Counts">The guesses</param>
/// <param name="TimeZone">The id of the zone the night window is reckoned in</param>
public sealed record LongTurnStateView(
    bool Enabled, DateTime? SinceUtc, LastReadingView? LastReading, ReadingReceiverView? Receiver, GuessCountsView Counts,
    string TimeZone);
