// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.Reading;

namespace CogiArt.Ratio.Api.Application.Habits;

/// <summary>The state of the reading for habits as the memory page shows it.</summary>
/// <param name="Enabled">Whether the owner turned it on</param>
/// <param name="SinceUtc">Since when</param>
/// <param name="Stopped">Whether it stopped itself after the owner's answers</param>
/// <param name="Receiver">Where the messages go, or null without a model</param>
/// <param name="MeasuredModel">The only model it was tried with</param>
/// <param name="TimeZone">The zone the hours are reckoned in</param>
/// <param name="LastReading">The last reading, or null when there was none</param>
/// <param name="Answers">Of the last counted answers, how many said that a habit was not right</param>
/// <param name="Waiting">Habits found that are not shown yet</param>
/// <param name="Declined">Habits kept only so that they are not asked again</param>
/// <param name="Habits">The shown ones, oldest first</param>
public sealed record HabitStateView(
    bool Enabled, DateTime? SinceUtc, bool Stopped, ReadingReceiverView? Receiver, string MeasuredModel, string TimeZone,
    HabitReadingView? LastReading, AnswerCount Answers, int Waiting, int Declined, IReadOnlyList<HabitView> Habits);
