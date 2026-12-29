// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Reading;

/// <summary>The parsed answer of a first call.</summary>
/// <param name="Matters">The usable matters in the order named</param>
/// <param name="Named">How many entries the answer held</param>
public sealed record LongTurnAnswer(IReadOnlyList<LongTurnMatter> Matters, int Named);
