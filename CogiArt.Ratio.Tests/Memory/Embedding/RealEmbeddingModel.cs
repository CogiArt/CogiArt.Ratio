// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Tests.Memory.Embedding;

/// <summary>
/// The folder with the real model for the tests that need it, named by RATIO_EMBEDDING_MODEL_DIR.
/// </summary>
internal static class RealEmbeddingModel
{
    internal const string Variable = "RATIO_EMBEDDING_MODEL_DIR";

    internal static string? Folder =>
        Environment.GetEnvironmentVariable(Variable) is { Length: > 0 } folder ? folder : null;
}
