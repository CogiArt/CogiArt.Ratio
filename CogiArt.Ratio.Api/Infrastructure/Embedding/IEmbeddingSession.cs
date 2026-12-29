// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Infrastructure.Embedding;

/// <summary>
/// A loaded model. Not safe for concurrent use; disposing it frees its memory and must never happen while <see cref="Embed"/> runs.
/// </summary>
public interface IEmbeddingSession : IDisposable
{
    /// <param name="text">What is turned into a vector of length one</param>
    /// <param name="cut">Which part of a too long text is kept</param>
    float[] Embed(string text, EmbeddingCut cut);
}
