// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Tests.Memory.Measure;

/// <summary>
/// A collection to measure. The file format is our own for now: <c>{"items":[{"id","text","quote"}],"questions":[{"language",
/// "text","expected":[id]}]}</c>.
/// </summary>
internal sealed record MeasureSet(IReadOnlyList<MeasureItem> Items, IReadOnlyList<MeasureQuestion> Questions);
