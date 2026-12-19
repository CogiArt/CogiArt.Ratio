// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Regista.Api.Domain.Constants;

/// <summary>
/// The caps and durations of the memory: an item's text, a quote (with its minimum length), the items block of the system prompt, the expiry of an unanswered
/// candidate, the review date of an item, the offers per conversation, and the pass's own caps (entries, rejections shown, input,
/// output, time). A pasted text is taken over word for word as a card's text up to <see cref="PastedVerbatimMaxChars"/>.
/// </summary>
public static class MemoryLimits
{
    public const int ItemMaxChars = 300;
    public const int QuoteMaxChars = 1_000;
    public const int QuoteMinChars = 12;
    public const int BlockMaxChars = 6_000;
    public const int CandidateExpiryDays = 90;
    public const int ReviewAfterDays = 180;
    public const int OffersPerConversation = 2;
    public const int PassMaxEntries = 3;
    public const int PassMaxRejections = 20;
    public const int PassMaxInputChars = 12_000;
    public const int PassMaxOutputTokens = 800;
    public const int PassTimeoutSeconds = 60;
    public const int PastedVerbatimMaxChars = ItemMaxChars;
    public const int EnumMaxLength = 20;
}
