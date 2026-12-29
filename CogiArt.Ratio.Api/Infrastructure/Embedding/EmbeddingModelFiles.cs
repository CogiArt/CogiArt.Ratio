// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;
using CogiArt.Ratio.Api.Domain.Constants;

namespace CogiArt.Ratio.Api.Infrastructure.Embedding;

/// <summary>
/// Checks the model folder before anything of it is used: an absolute path, both files present and with the pinned SHA-256. The model
/// asks again before every load. A file whose size and last-write time are still those of the last successful check is not hashed again
/// (hashing the model file takes about half a second, which a first question does not have). That catches a replaced, truncated or
/// rewritten file; it does not catch a change that keeps or restores both values, nor one between the check and the opening of the file.
/// Not safe for concurrent use.
/// </summary>
public sealed class EmbeddingModelFiles
{
    private static readonly (string File, string Sha256)[] Pinned =
    [
        (EmbeddingModelPins.TokenizerFile, EmbeddingModelPins.TokenizerSha256),
        (EmbeddingModelPins.ModelFile, EmbeddingModelPins.ModelSha256),
    ];

    private readonly string _directory;
    private readonly IReadOnlyList<(string File, string Sha256)> _pinned;
    private readonly Dictionary<string, (long Length, DateTime WrittenUtc)> _accepted = new(StringComparer.Ordinal);

    /// <param name="directory">The configured model folder</param>
    public EmbeddingModelFiles(string directory) : this(directory, Pinned)
    {
    }

    /// <param name="directory">The model folder</param>
    /// <param name="pinned">The files below it and their SHA-256</param>
    internal EmbeddingModelFiles(string directory, IReadOnlyList<(string File, string Sha256)> pinned)
    {
        _directory = directory;
        _pinned = pinned;
    }

    /// <returns>Why the folder cannot be used, or null when it can</returns>
    public string? Problem()
    {
        if (!Path.IsPathFullyQualified(_directory))
        {
            return "the model folder is not an absolute path";
        }

        if (!Directory.Exists(_directory))
        {
            return "the model folder does not exist";
        }

        try
        {
            foreach (var (file, sha256) in _pinned)
            {
                var path = Path.Combine(_directory, file);
                var named = new FileInfo(path);
                if (!named.Exists)
                {
                    return $"the file {file} is missing";
                }

                var target = named.ResolveLinkTarget(returnFinalTarget: true) as FileInfo ?? named;
                var stamp = (target.Length, target.LastWriteTimeUtc);
                if (_accepted.TryGetValue(file, out var accepted) && accepted == stamp)
                {
                    continue;
                }

                _accepted.Remove(file);
                using var stream = File.OpenRead(path);
                if (!string.Equals(Convert.ToHexString(SHA256.HashData(stream)), sha256, StringComparison.OrdinalIgnoreCase))
                {
                    return $"the file {file} does not have the pinned SHA-256";
                }

                _accepted[file] = stamp;
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return $"the model files cannot be read ({exception.GetType().Name})";
        }

        return null;
    }
}
