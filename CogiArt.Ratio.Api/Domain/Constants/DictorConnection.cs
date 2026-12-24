// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Domain.Constants;

/// <summary>
/// What a setup may connect Ratio to: Dictor, under the key it has on a server (its <c>APP</c>), and the tools the setup sets to "ask"
/// (read from <c>CogiArt.Dictor.Api/Application/Mcp/McpToolCatalog</c>). Any other tool of Dictor stays off until the owner accepts it.
/// </summary>
public static class DictorConnection
{
    public const string App = "dictor";
    public const string ListDrafts = "list_drafts";
    public const string GetDraft = "get_draft";

    public static readonly string[] Tools =
        [DictorJobProtocol.CreateDraft, DictorJobProtocol.ReviseDraft, DictorJobProtocol.GetWritingResult, ListDrafts, GetDraft];
}
