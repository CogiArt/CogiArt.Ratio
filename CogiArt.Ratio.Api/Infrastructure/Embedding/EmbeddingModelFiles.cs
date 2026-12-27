// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;
using CogiArt.Ratio.Api.Domain.Constants;

namespace CogiArt.Ratio.Api.Infrastructure.Embedding;

/// <summary>
/// Checks the model folder before anything of it is used: an absolute path, both files present and with the pinned SHA-256.
/// </summary>
public static class EmbeddingModelFiles
{
    private static readonly (string File, string Sha256)[] Pinned =
    [
        (EmbeddingModelPins.TokenizerFile, EmbeddingModelPins.TokenizerSha256),
        (EmbeddingModelPins.ModelFile, EmbeddingModelPins.ModelSha256),
    ];

    /// <param name="directory">The configured model folder</param>
    /// <returns>Why the folder cannot be used, or null when it can</returns>
    public static string? Problem(string directory)
    {
        if (!Path.IsPathFullyQualified(directory))
        {
            return "the model folder is not an absolute path";
        }

        if (!Directory.Exists(directory))
        {
            return "the model folder does not exist";
        }

        try
        {
            foreach (var (file, sha256) in Pinned)
            {
                var path = Path.Combine(directory, file);
                if (!File.Exists(path))
                {
                    return $"the file {file} is missing";
                }

                using var stream = File.OpenRead(path);
                if (!string.Equals(Convert.ToHexString(SHA256.HashData(stream)), sha256, StringComparison.OrdinalIgnoreCase))
                {
                    return $"the file {file} does not have the pinned SHA-256";
                }
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return $"the model files cannot be read ({exception.GetType().Name})";
        }

        return null;
    }
}
