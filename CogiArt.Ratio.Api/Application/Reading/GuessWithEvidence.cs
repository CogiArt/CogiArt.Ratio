// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Domain.Reading;

namespace CogiArt.Ratio.Api.Application.Reading;

/// <summary>A shown, waiting guess and the run it rests on.</summary>
public sealed record GuessWithEvidence(MemoryGuess Guess, MemoryGuessEvidence Evidence);
