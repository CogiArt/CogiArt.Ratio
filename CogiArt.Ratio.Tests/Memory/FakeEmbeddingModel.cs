// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;
using System.Text;
using CogiArt.Ratio.Api.Application.Memory;
using CogiArt.Ratio.Api.Domain.Constants;

namespace CogiArt.Ratio.Tests.Memory;

/// <summary>
/// Deterministic stand-in for an embedding model, only in the tests: the vector of a text follows from its words alone (every word
/// adds one direction), so texts that share words are close. It can be told to fail a number of calls.
/// </summary>
/// <param name="modelId">The identifier it reports</param>
internal sealed class FakeEmbeddingModel(string modelId = "fake-a") : IEmbeddingModel
{
    public bool IsAvailable { get; set; } = true;

    public bool UnavailableAfterFailure { get; set; }

    public string ModelId { get; set; } = modelId;

    public int FailuresLeft { get; set; }

    public string? AlwaysFailsOn { get; set; }

    public List<string> Embedded { get; } = [];

    public Task<float[]> EmbedQueryAsync(string text, CancellationToken cancellationToken) => Task.FromResult(Vector(text));

    public Task<float[]> EmbedItemAsync(string text, CancellationToken cancellationToken)
    {
        if (FailuresLeft > 0)
        {
            FailuresLeft--;
            IsAvailable = !UnavailableAfterFailure;
            throw new InvalidOperationException("The fake model fails.");
        }

        if (AlwaysFailsOn is { } marker && text.Contains(marker, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("The fake model can never embed this text.");
        }

        Embedded.Add(text);
        return Task.FromResult(Vector(text));
    }

    internal static float[] Vector(string text)
    {
        var vector = new float[MemoryEmbeddingLimits.Dimension];
        foreach (var word in text.ToLowerInvariant().Split([' ', '\n', '.', ',', '?'], StringSplitOptions.RemoveEmptyEntries))
        {
            var hash = SHA256.HashData(Encoding.UTF8.GetBytes(word));
            vector[BitConverter.ToUInt16(hash) % vector.Length] += 1;
        }

        return vector;
    }
}
