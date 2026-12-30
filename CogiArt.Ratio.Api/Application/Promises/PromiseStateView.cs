// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.Reading;

namespace CogiArt.Ratio.Api.Application.Promises;

/// <summary>The reading for promises as the pages show it.</summary>
/// <param name="Enabled">The switch</param>
/// <param name="SinceUtc">Since when it is on, or null</param>
/// <param name="Receiver">The model the messages go to, or null when none is set up</param>
/// <param name="MeasuredModel">The model the search was tried with</param>
/// <param name="TimeZone">The id of the zone the hours are reckoned in</param>
/// <param name="LastRoundUtc">When the last round started, or null</param>
/// <param name="NotKept">Lines of the last round that were named and not kept</param>
/// <param name="Unanswered">Messages of the last round for which the model gave no usable answer</param>
/// <param name="LeftForNextDay">Messages still waiting after a round of today, otherwise none</param>
/// <param name="Hint">The counter's numbers while it advises to switch off, or null</param>
/// <param name="Halted">Whether the counter stopped the reading and it was not switched on again</param>
/// <param name="Lines">Open lines and ended ones that can still be taken back, oldest first</param>
/// <param name="OffersEnabled">The switch of the offers of help</param>
/// <param name="OfferHint">The counter's numbers while offers come only once in seven days, or null</param>
/// <param name="OffersHalted">Whether the counter stopped the offers and they were not switched on again</param>
public sealed record PromiseStateView(
    bool Enabled, DateTime? SinceUtc, ReadingReceiverView? Receiver, string MeasuredModel, string TimeZone, DateTime? LastRoundUtc,
    int NotKept, int Unanswered, int LeftForNextDay, AnswerCount? Hint, bool Halted, IReadOnlyList<PromiseView> Lines,
    bool OffersEnabled, AnswerCount? OfferHint, bool OffersHalted);
