// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Domain.Constants;

/// <summary>
/// Dictor's list of orders as its MCP tool <see cref="ListDrafts"/> answers it (read from <c>CogiArt.Dictor.Api/Application/Mcp</c>):
/// inside its untrusted frame an array of orders, each with <see cref="DictorJobProtocol.OrderIdKey"/>, the order's own
/// <see cref="CreatedUtcKey"/>, the <see cref="InsertedValuesKey"/> mark and <see cref="LatestDraftKey"/> (null, or an object with its
/// own mark). <see cref="EntryKeys"/> and <see cref="LatestDraftKeys"/> are all keys Dictor writes there, always every one; when Dictor
/// adds a key, a list with a marked entry is withheld as a whole until it is added here too. <see cref="GetDraft"/> reads one of these
/// orders; <see cref="ReadTools"/> are the tools whose answers must carry the mark.
/// </summary>
public static class DictorListProtocol
{
    public const string ListDrafts = "list_drafts";
    public const string GetDraft = "get_draft";
    public const string CreatedUtcKey = "createdUtc";
    public const string LatestDraftKey = "latestDraft";
    public const string InsertedValuesKey = "insertedValues";
    private const string StateKey = "state";

    public static readonly string[] ReadTools = [ListDrafts, GetDraft];

    public static readonly string[] EntryKeys =
    [
        DictorJobProtocol.OrderIdKey, "subject", StateKey, "currentRound", CreatedUtcKey, "viaTool", "pendingQuestion", InsertedValuesKey,
        LatestDraftKey,
    ];

    public static readonly string[] LatestDraftKeys =
        ["draftId", "round", StateKey, "templateKey", "format", CreatedUtcKey, InsertedValuesKey];
}
