// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.Reading;

namespace CogiArt.Ratio.Api.Application.Habits;

/// <summary>A habit one reading named, with its checked evidence.</summary>
/// <param name="Sentence">The English sentence</param>
/// <param name="Messages">The messages it is kept with, from at least three conversations</param>
/// <param name="NamedRunIds">The runs of all messages the answer named, also those over the limit; they tell a stored habit again</param>
public sealed record FoundHabit(string Sentence, IReadOnlyList<ReadingMessage> Messages, IReadOnlySet<Guid> NamedRunIds);
