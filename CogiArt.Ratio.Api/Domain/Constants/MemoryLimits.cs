// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Domain.Constants;

/// <summary>
/// The caps and durations of the memory: an item's text, a quote (with its minimum length), the items block of the system prompt, the expiry of an unanswered
/// candidate, the review date of an item, the offers per conversation, the most proposals of one conversation that still count as few (all cards) and as normal (cards and a line; above it one collecting card), and the pass's own caps (entries, rejections shown, input,
/// output, time), and the stage-2 caps of keywords (count, length, prefix match), of a keyword that connects entries of the two groups, of the selected anchored items in a run and in the pass, of the selected block (of the keyword selection, and of a run with an offer by meaning) and
/// of the source quote shown in it, and of active anchored items. The days written on the facts about the owner have room of their own in both caps that count them, so nothing that fitted without them falls out. A pasted text is taken over word for word as a card's text up to <see cref="PastedVerbatimMaxChars"/>.
/// </summary>
public static class MemoryLimits
{
    public const int ItemMaxChars = 300;
    public const int QuoteMaxChars = 1_000;
    public const int QuoteMinChars = 4;
    public const int FactQuoteMinChars = 2;
    public const string PhoneMinDigitsText = "7";
    public const int BlockMaxChars = 6_000;
    public const int CandidateExpiryDays = 90;
    public const int ReviewAfterDays = 180;
    public const int OffersPerConversation = 2;
    public const int DoseFewMax = 2;
    public const int DoseNormalMax = 5;
    public const int PassMaxEntries = 3;
    public const int PassMaxRejections = 20;
    public const int PassMaxInputChars = 12_000;
    public const int PassMaxOutputTokens = 2_000;
    public const int PassTimeoutSeconds = 60;
    public const int PastedVerbatimMaxChars = ItemMaxChars;
    public const int KeywordsMaxPerItem = 8;
    public const int KeywordMinChars = 2;
    public const int KeywordMaxChars = 40;
    public const int KeywordPrefixMinChars = 4;
    public const int ContradictionKeywordMinChars = 4;
    public const int OwnerFactsMaxItems = 20;
    public const int OwnerFactDateChars = 21;
    public const int OwnerFactsDatesMaxChars = OwnerFactsMaxItems * OwnerFactDateChars;
    public const int OwnerFactsBlockMaxChars = 6_000 + OwnerFactsDatesMaxChars;
    public const int SendAllMaxItems = 20;
    public const int SendAllMaxChars = BlockMaxChars + SelectedBlockMaxChars + OwnerFactsDatesMaxChars;
    public const int SelectedMaxItems = 6;
    public const int SelectedBlockMaxChars = 3_600;
    public const int OfferBlockMaxChars = 7_306;
    public const int SourceQuoteMaxChars = 200;
    public const int AnchoredMaxActive = 500;
    public const int PassMaxSelected = 10;
    public const int WeightRoundingDecimals = 9;
    public const int EnumMaxLength = 20;
}
