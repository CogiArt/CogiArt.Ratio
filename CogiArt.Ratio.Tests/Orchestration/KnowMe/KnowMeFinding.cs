// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Tests.Orchestration.KnowMe;

/// <summary>How one expected or surplus value came out.</summary>
/// <param name="Source">What was judged: the model's answer, the card made of it, or the memory pass</param>
/// <param name="Outcome">Right, missing or wrong</param>
/// <param name="Field">The field, or the fact</param>
/// <param name="Expected">The first accepted value, or null when the field must stay empty</param>
/// <param name="Found">What was found, or null</param>
internal sealed record KnowMeFinding(string Source, KnowMeOutcome Outcome, string Field, string? Expected, string? Found);
