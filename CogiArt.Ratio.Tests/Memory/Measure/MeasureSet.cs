// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Tests.Memory.Measure;

/// <summary>
/// A collection to measure.
/// </summary>
internal sealed record MeasureSet(IReadOnlyList<MeasureItem> Items, IReadOnlyList<MeasureQuestion> Questions);
