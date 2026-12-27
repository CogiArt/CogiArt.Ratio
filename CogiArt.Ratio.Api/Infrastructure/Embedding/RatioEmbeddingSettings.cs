// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Infrastructure.Embedding;

/// <summary>
/// The configuration of the embedding model. <see cref="ModelDirectoryKey"/> names the absolute folder that holds the model files;
/// unset or empty, Ratio runs without a model.
/// </summary>
public static class RatioEmbeddingSettings
{
    public const string ModelDirectoryKey = "Memory:Embedding:ModelDirectory";
}
