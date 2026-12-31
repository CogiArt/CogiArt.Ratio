// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Tests.Orchestration.KnowMe;

/// <summary>One fact the memory pass should name for a message.</summary>
/// <param name="Field">The field of «About me», or null for a fact without one</param>
/// <param name="Says">Words of which at least one stands in the fact's text</param>
internal sealed record KnowMeFact(string? Field, string[] Says);
