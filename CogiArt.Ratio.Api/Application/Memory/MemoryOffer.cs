// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Domain.Memory;

namespace CogiArt.Ratio.Api.Application.Memory;

/// <summary>What one offer step handed out.</summary>
/// <param name="Cards">The candidates to show as cards now</param>
/// <param name="Dose">Normal or Many when this step handed out a proposal that got no card, else null, so the line or collecting card stays where it is</param>
public sealed record MemoryOffer(IReadOnlyList<MemoryCandidate> Cards, MemoryDose? Dose);
