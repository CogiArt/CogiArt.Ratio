// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;
using System.Text;

namespace CogiArt.Ratio.Api.Application.Memory;

/// <summary>
/// What is embedded for an item (its text and the owner's original words, on two lines) and the hash that tells whether a stored
/// vector still belongs to it.
/// </summary>
public static class MemoryEmbeddingText
{
    public static string Of(MemoryEmbeddingSource source) => $"{source.Text}\n{source.OriginQuote}";

    public static string Hash(string text) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
}
