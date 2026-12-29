// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Domain.Constants;
using Microsoft.ML.OnnxRuntime;
using Tokenizers.DotNet;

namespace CogiArt.Ratio.Api.Infrastructure.Embedding;

/// <summary>
/// The model in ONNX Runtime with its tokenizer. The graph neither pools nor normalises: the vector of the first token is taken and
/// scaled to length one. No prefix for a question or an entry; the tokenizer adds the start and end token.
/// </summary>
public sealed class OnnxEmbeddingSession : IEmbeddingSession
{
    private const string InputIds = "input_ids";
    private const string AttentionMask = "attention_mask";
    private const string HiddenState = "last_hidden_state";
    private const long Attend = 1;

    private readonly InferenceSession _session;
    private readonly Tokenizer _tokenizer;

    /// <param name="directory">A folder that passed <see cref="EmbeddingModelFiles.Problem"/></param>
    public OnnxEmbeddingSession(string directory)
    {
        OnnxRuntimeTelemetry.Disable();
        OrtEnv.Instance().DisableTelemetryEvents();
        using var options = new Microsoft.ML.OnnxRuntime.SessionOptions
        {
            IntraOpNumThreads = EmbeddingModelPins.IntraOpThreads,
            InterOpNumThreads = EmbeddingModelPins.InterOpThreads,
        };
        _session = new InferenceSession(Path.Combine(directory, EmbeddingModelPins.ModelFile), options);
        try
        {
            _tokenizer = new Tokenizer(vocabPath: Path.Combine(directory, EmbeddingModelPins.TokenizerFile));
        }
        catch
        {
            _session.Dispose();
            throw;
        }
    }

    public float[] Embed(string text, EmbeddingCut cut)
    {
        var ids = TokenIds(text, cut);
        var mask = new long[ids.Length];
        Array.Fill(mask, Attend);
        long[] shape = [1, ids.Length];
        using var idValue = OrtValue.CreateTensorValueFromMemory(ids, shape);
        using var maskValue = OrtValue.CreateTensorValueFromMemory(mask, shape);
        using var run = new RunOptions();
        using var outputs = _session.Run(run, [InputIds, AttentionMask], [idValue, maskValue], [HiddenState]);
        return Normalised(outputs[0].GetTensorDataAsSpan<float>()[..MemoryEmbeddingLimits.Dimension].ToArray());
    }

    /// <summary>The token ids the model gets: at most <see cref="EmbeddingModelPins.MaxTokens"/>.</summary>
    internal long[] TokenIds(string text, EmbeddingCut cut) => Cut(_tokenizer.Encode(text), cut);

    /// <summary>
    /// The first and the last token of the whole text (start and end token; the first one is what the pooling reads) and between
    /// them as many tokens as fit, from the start or from the end of the text.
    /// </summary>
    internal static long[] Cut(IReadOnlyList<uint> all, EmbeddingCut cut)
    {
        var ids = new long[Math.Min(all.Count, EmbeddingModelPins.MaxTokens)];
        var skipped = cut == EmbeddingCut.KeepEnd ? all.Count - ids.Length : 0;
        for (var index = 1; index < ids.Length - 1; index++)
        {
            ids[index] = all[skipped + index];
        }

        ids[0] = all[0];
        ids[^1] = all[^1];
        return ids;
    }

    public void Dispose()
    {
        _session.Dispose();
        _tokenizer.Dispose();
    }

    private static float[] Normalised(float[] vector)
    {
        var length = MathF.Sqrt(vector.Sum(value => value * value));
        if (length > 0)
        {
            for (var index = 0; index < vector.Length; index++)
            {
                vector[index] /= length;
            }
        }

        return vector;
    }
}
