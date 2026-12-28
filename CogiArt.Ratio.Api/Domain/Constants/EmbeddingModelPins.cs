// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Domain.Constants;

/// <summary>
/// The embedding model Ratio runs and how it runs it. The files are accepted only with these SHA-256 sums, taken at the revision
/// <see cref="Revision"/> (<c>deploy/fetch-embedding-model.sh</c> fetches exactly them, parity test). <see cref="ModelId"/> names
/// model, revision (its first characters), precision, dimension, pooling and token limit, so that vectors of another one never count
/// (a test ties it to the values). A text is cut at <see cref="MaxTokens"/> tokens, start and end token kept; a loaded model
/// is released after <see cref="IdleUnload"/> without use.
/// </summary>
public static class EmbeddingModelPins
{
    public const string Name = "granite-embedding-97m-multilingual-r2";
    public const string Revision = "d0638e6c9b1f30388df3fd3187951b547c422883";
    public const string ModelId = Name + ":d0638e6c:fp32:384:cls:t512";
    public const string ModelFile = "onnx/model.onnx";
    public const string ModelSha256 = "68e592b160673d30250824c1116bc6ab33f70efb22b97c9e1d7ce1e69c1c9d70";
    public const string TokenizerFile = "tokenizer.json";
    public const string TokenizerSha256 = "4f2842d568e2724370aec203652a42ac783c7937f8347a1a2cc7506d71f1582f";
    public const int MaxTokens = 512;
    public const int IntraOpThreads = 2;
    public const int InterOpThreads = 1;
    public static readonly TimeSpan IdleUnload = TimeSpan.FromMinutes(10);
    public static readonly TimeSpan ShutdownWait = TimeSpan.FromSeconds(5);
}
