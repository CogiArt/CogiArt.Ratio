// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Tests.Memory.Measure;

/// <summary>
/// One entry of the measured collection: <paramref name="Text"/> and <paramref name="Quote"/> are embedded as in the product;
/// <paramref name="Kind"/> is the memory kind, <paramref name="Pair"/> names near-duplicates and
/// <paramref name="PairType"/> in what they differ.
/// </summary>
internal sealed record MeasureItem(string Id, string Text, string Quote, string Kind = "Project", string? Pair = null, string? PairType = null);
