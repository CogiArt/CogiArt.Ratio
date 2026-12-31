// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Tests.Orchestration.KnowMe;

/// <summary>One message of an invented conversation, of Ratio or of the person.</summary>
/// <param name="Ratio">What Ratio says, or null</param>
/// <param name="Person">What the person says, or null</param>
/// <param name="Memory">What the memory pass should name for the person's message: null asks it nothing, an empty list expects no fact</param>
internal sealed record KnowMeTurn(string? Ratio, string? Person, KnowMeFact[]? Memory = null);
