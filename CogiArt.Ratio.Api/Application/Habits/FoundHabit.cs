// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.Reading;

namespace CogiArt.Ratio.Api.Application.Habits;

/// <summary>A habit one reading named, with its checked evidence.</summary>
/// <param name="Sentence">The English sentence</param>
/// <param name="Messages">The messages it rests on, from at least three conversations</param>
public sealed record FoundHabit(string Sentence, IReadOnlyList<ReadingMessage> Messages);
