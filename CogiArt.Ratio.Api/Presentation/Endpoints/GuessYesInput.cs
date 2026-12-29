// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Presentation.Endpoints;

/// <summary>The body of the owner's yes to a guess.</summary>
/// <param name="Matter">The matter as the owner left or edited it; absent keeps the guessed one</param>
/// <param name="Month">1 to 12, or absent</param>
/// <param name="TextKind">"Speech" when the owner typed or dictated an edited matter; anything else counts as pasted</param>
public sealed record GuessYesInput(string? Matter = null, int? Month = null, string? TextKind = null);
