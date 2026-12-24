// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Domain.Constants;

/// <summary>
/// Limits of the memory vectors: <see cref="Dimension"/> is the size of one vector (the column of the migration has the same),
/// <see cref="BatchSize"/> the number of items the background job computes in one run, <see cref="SearchLimit"/> the most hits of
/// one search (high enough that always-on items never crowd out a project or decision), <see cref="IdleDelay"/> the pause after a run that left nothing, <see cref="RetryDelay"/> the pause after a failure.
/// </summary>
public static class MemoryEmbeddingLimits
{
    public const int Dimension = 384;
    public const int BatchSize = 16;
    public const int SearchLimit = 1_000;
    public static readonly TimeSpan IdleDelay = TimeSpan.FromSeconds(30);
    public static readonly TimeSpan RetryDelay = TimeSpan.FromMinutes(2);
}
