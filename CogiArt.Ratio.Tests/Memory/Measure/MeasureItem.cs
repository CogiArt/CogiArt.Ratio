// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Tests.Memory.Measure;

/// <summary>
/// One memory of the measured collection: <paramref name="Text"/> and <paramref name="Quote"/> are embedded as in the product.
/// </summary>
internal sealed record MeasureItem(string Id, string Text, string Quote);
