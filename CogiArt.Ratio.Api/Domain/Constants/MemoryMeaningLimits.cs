// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Domain.Constants;

/// <summary>
/// Limits of the selection by meaning: at most <see cref="MaxItems"/> items are chosen by meaning alone, from the cosine similarity
/// <see cref="MinSimilarity"/> up (a start value of the design; measured with <c>granite-embedding-97m-multilingual-r2</c> on an invented
/// set: the right entry was chosen for 121 of 132 anchored questions, and 18 of 40 foreign questions still got an entry, so no
/// threshold separates cleanly); a newest message of fewer than
/// <see cref="ShortQueryChars"/> characters takes the message before along; the question holds at most <see cref="QueryMaxChars"/>
/// characters; a search that takes longer than <see cref="SearchTimeout"/> is given up.
/// </summary>
public static class MemoryMeaningLimits
{
    public const int MaxItems = 3;
    public const double MinSimilarity = 0.805;
    public const int ShortQueryChars = 40;
    public const int QueryMaxChars = 2_000;
    public static readonly TimeSpan SearchTimeout = TimeSpan.FromSeconds(2);
}
