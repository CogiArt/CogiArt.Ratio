// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Tests.Memory.Measure;

/// <summary>
/// One question of the collection. <paramref name="Expected"/> names the items that answer it; an empty list is a foreign question,
/// which no item should match.
/// </summary>
internal sealed record MeasureQuestion(string Language, string Text, IReadOnlyList<string> Expected);
