// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Infrastructure.Embedding;

/// <summary>
/// Which part of a text that is longer than the token limit the model gets: the end for a question (the owner's newest words),
/// the start for a stored entry. The first and the last token of the whole text (start and end token) stay in both.
/// </summary>
public enum EmbeddingCut
{
    KeepStart,
    KeepEnd,
}
