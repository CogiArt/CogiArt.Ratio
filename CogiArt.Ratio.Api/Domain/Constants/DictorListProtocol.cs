// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Domain.Constants;

/// <summary>
/// Dictor's list of orders as its MCP tool <see cref="ListDrafts"/> answers it (read from <c>CogiArt.Dictor.Api/Application/Mcp</c>):
/// inside its untrusted frame an array of orders, each with <see cref="DictorJobProtocol.OrderIdKey"/>, the order's own
/// <see cref="CreatedUtcKey"/>, the <c>insertedValues</c> mark and <see cref="LatestDraftKey"/> (null, or an object with its own mark).
/// </summary>
public static class DictorListProtocol
{
    public const string ListDrafts = "list_drafts";
    public const string CreatedUtcKey = "createdUtc";
    public const string LatestDraftKey = "latestDraft";
}
