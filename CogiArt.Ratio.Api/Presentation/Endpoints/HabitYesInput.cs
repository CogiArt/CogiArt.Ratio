// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Domain.Memory;

namespace CogiArt.Ratio.Api.Presentation.Endpoints;

/// <summary>The body of the owner's yes to a supposed habit.</summary>
/// <param name="Text">The sentence as the owner left or edited it; absent keeps the shown one</param>
/// <param name="Kind">Preference, rule or project; it may be absent only when one was proposed</param>
/// <param name="Keywords">The keywords of a project; absent keeps the proposed ones</param>
/// <param name="TextKind">"Speech" when the owner typed or dictated an edited sentence; anything else counts as pasted</param>
public sealed record HabitYesInput(
    string? Text = null, MemoryKind? Kind = null, IReadOnlyList<string?>? Keywords = null, string? TextKind = null);
