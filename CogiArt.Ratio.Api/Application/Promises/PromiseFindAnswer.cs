// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Promises;

/// <summary>The parsed answer of the finder.</summary>
/// <param name="Lines">The usable lines in the order named</param>
/// <param name="Named">How many entries the answer held</param>
public sealed record PromiseFindAnswer(IReadOnlyList<PromiseLine> Lines, int Named);
