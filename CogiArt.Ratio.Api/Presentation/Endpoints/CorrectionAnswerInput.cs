// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Presentation.Endpoints;

/// <summary>The body of the owner's answer to the question under a run that changed a draft.</summary>
/// <param name="Answer">Remember a new rule, change an existing one, or only this time</param>
/// <param name="Text">The rule exactly as the owner saw it; needed for the first two</param>
/// <param name="ItemId">The rule to change; needed for that answer alone</param>
/// <param name="TextKind">"Speech" when the text is the owner's own words or was typed or dictated; anything else counts as pasted</param>
public sealed record CorrectionAnswerInput(CorrectionAnswer? Answer = null, string? Text = null, Guid? ItemId = null, string? TextKind = null);
