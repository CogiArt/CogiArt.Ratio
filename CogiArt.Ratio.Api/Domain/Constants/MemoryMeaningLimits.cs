// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Domain.Constants;

/// <summary>
/// Limits of the selection by meaning: at most <see cref="OfferMaxItems"/> projects and decisions are offered by meaning, without a
/// similarity cut-off, the first <see cref="OfferFromNewestAlone"/> places from the newest message alone; besides them at most
/// <see cref="KeywordExtraMaxItems"/> keyword hits outside the offer. A question holds at most <see cref="QueryMaxChars"/>
/// characters; the searches of a run that take longer than <see cref="SearchTimeout"/> together are given up. The call for a search
/// sentence reads the last <see cref="SentenceMessages"/> messages of the owner, has its own limit <see cref="SentenceTimeout"/>,
/// and a model that gave no sentence <see cref="SentenceMissesBeforePause"/> times in a row is left alone for <see cref="SentencePause"/>.
/// </summary>
public static class MemoryMeaningLimits
{
    public const int OfferMaxItems = 10;
    public const int OfferFromNewestAlone = 7;
    public const int KeywordExtraMaxItems = 3;
    public const int QueryMaxChars = 2_000;
    public const int SentenceMessages = 3;
    public const int SentenceMaxOutputTokens = 200;
    public const double SentenceTemperature = 0.2;
    public const int SentenceMissesBeforePause = 3;
    public static readonly TimeSpan SearchTimeout = TimeSpan.FromSeconds(2);
    public static readonly TimeSpan SentenceTimeout = TimeSpan.FromSeconds(2);
    public static readonly TimeSpan SentencePause = TimeSpan.FromMinutes(10);
}
