// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Domain.Memory;

namespace CogiArt.Ratio.Api.Presentation.Endpoints;

/// <summary>
/// The body of an item change: the owner's new text, stored exactly as written, and optionally new keywords and a new kind.
/// </summary>
/// <param name="Text">The owner's text</param>
/// <param name="Keywords">The owner's keywords (replace the stored ones; absent keeps them); a null element is refused</param>
/// <param name="Kind">The owner's kind (absent keeps the stored kind); an undefined value is a bad body</param>
/// <param name="TextKind">"Speech" when the owner typed or dictated the text; anything else counts as pasted</param>
public sealed record MemoryTextInput(string? Text, IReadOnlyList<string?>? Keywords = null, MemoryKind? Kind = null, string? TextKind = null);
