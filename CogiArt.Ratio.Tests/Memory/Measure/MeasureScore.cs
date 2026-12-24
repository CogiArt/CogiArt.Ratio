// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Tests.Memory.Measure;

/// <summary>
/// One question with the similarity of every item, in any order.
/// </summary>
internal sealed record MeasureScore(MeasureQuestion Question, IReadOnlyList<(string ItemId, double Similarity)> Items);
