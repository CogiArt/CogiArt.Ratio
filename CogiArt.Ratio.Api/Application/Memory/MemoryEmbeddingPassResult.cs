// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Memory;

/// <summary>
/// The outcome of one run of the background job: <paramref name="More"/> is true when items are left beyond this batch.
/// </summary>
public sealed record MemoryEmbeddingPassResult(int Saved, int Failed, bool More);
