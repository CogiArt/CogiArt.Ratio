// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Tests.Memory.Measure;

/// <summary>
/// What one threshold gives for a set of questions: of <paramref name="Questions"/> questions with an expected item,
/// <paramref name="Found"/> had one among the meaning places; of <paramref name="Foreign"/> foreign questions,
/// <paramref name="FalseHits"/> still got an item.
/// </summary>
internal sealed record MeasureRow(string Language, double Threshold, int Questions, int Found, int Foreign, int FalseHits);
