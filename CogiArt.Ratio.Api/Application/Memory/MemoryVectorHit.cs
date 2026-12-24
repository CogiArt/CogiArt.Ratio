// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Memory;

/// <summary>
/// One hit of the meaning search: <paramref name="Similarity"/> is the cosine similarity, 1 for the same direction.
/// </summary>
public sealed record MemoryVectorHit(Guid ItemId, double Similarity);
