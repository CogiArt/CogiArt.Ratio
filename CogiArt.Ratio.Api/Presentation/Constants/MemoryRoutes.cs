// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Presentation.Constants;

/// <summary>
/// The owner's memory routes, the problem titles and the problem codes the UI maps to its texts.
/// </summary>
public static class MemoryRoutes
{
    public const string Overview = "api/memory";
    public const string Vectors = "api/memory/vectors";
    public const string Waiting = "api/memory/waiting";
    public const string CandidateDecision = "api/memory/candidates/{candidateId:guid}/decision";
    public const string Candidate = "api/memory/candidates/{candidateId:guid}";
    public const string Item = "api/memory/items/{itemId:guid}";
    public const string ItemWithdraw = "api/memory/items/{itemId:guid}/withdraw";
    public const string ProblemCodeKey = "code";
    public const string TextInvalidCode = "TextInvalid";
    public const string MemoryFullCode = "MemoryFull";
    public const string NotAllowedCode = "NotAllowed";
    public const string DuplicateCode = "Duplicate";
    public const string ReplacedItemChangedCode = "ReplacedItemChanged";
    public const string KeywordsInvalidCode = "KeywordsInvalid";
    public const string TextInvalidTitle = "The text is empty or longer than 300 characters.";
    public const string MemoryFullTitle = "The memory is full. Withdraw or shorten an item first.";
    public const string NotAllowedTitle = "This entry cannot be changed in its current state.";
    public const string DuplicateTitle = "The same text already applies.";
    public const string ReplacedItemChangedTitle = "The item this proposal replaces has changed in the meantime.";
    public const string KeywordsInvalidTitle = "A project or decision needs one to eight keywords of 2 to 40 characters; a preference or rule takes none.";
}
