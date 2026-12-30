// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Api.Domain.Habits;

namespace CogiArt.Ratio.Api.Infrastructure.Persistence.Habits;

/// <summary>Notes the owner's answers on the switch, without what they were about.</summary>
internal static class HabitAnswers
{
    /// <param name="row">The owner's switch, tracked</param>
    /// <param name="wrong">True when the owner said that the habit is not right</param>
    internal static void Note(MemoryHabitSwitch row, bool wrong) =>
        row.WrongAnswers = row.WrongAnswers.Append(wrong).TakeLast(HabitLimits.AnswersCounted).ToList();
}
