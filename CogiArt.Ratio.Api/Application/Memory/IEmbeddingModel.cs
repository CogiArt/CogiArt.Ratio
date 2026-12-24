// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Memory;

/// <summary>
/// Turns a text into a vector on the machine Ratio runs on. <c>ModelId</c> names model, precision, dimension and input format;
/// vectors of different identifiers are never compared. A question and a stored entry are asked for separately, because some models
/// need a different prefix for each. Without a model <c>IsAvailable</c> is false and nothing is computed.
/// </summary>
public interface IEmbeddingModel
{
    bool IsAvailable { get; }

    string ModelId { get; }

    /// <param name="text">What is searched for</param>
    /// <param name="cancellationToken">Ends the computation</param>
    Task<float[]> EmbedQueryAsync(string text, CancellationToken cancellationToken);

    /// <param name="text">An entry that will be searched</param>
    /// <param name="cancellationToken">Ends the computation</param>
    Task<float[]> EmbedItemAsync(string text, CancellationToken cancellationToken);
}
