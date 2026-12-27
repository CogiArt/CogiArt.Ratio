// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Tests.Memory.Embedding;

/// <summary>
/// One sentence with the token ids and the normalised vector the model gives in Python (ONNX Runtime and tokenizers).
/// </summary>
internal sealed record ReferenceVector(string Text, long[] Ids, float[] Vector);
