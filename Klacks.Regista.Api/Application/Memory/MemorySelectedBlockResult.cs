// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Regista.Api.Application.Memory;

/// <summary>
/// The selected prompt block: its text (empty when nothing is included), the matches that stand in it, and whether a match was left out for length.
/// </summary>
/// <param name="Text">The block text with heading and lines, empty without lines</param>
/// <param name="Included">The matches that have a line, in rank order</param>
/// <param name="Capped">True when a match was skipped because its line did not fit</param>
public sealed record MemorySelectedBlockResult(string Text, IReadOnlyList<MemorySelectionMatch> Included, bool Capped);
