// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Domain.Constants;

/// <summary>
/// What a setup may connect Ratio to beside Dictor: Auditus, under the key it has on a server, and the tools the setup accepts
/// (read from <c>CogiArt.Auditus.Api/Application/Constants/AssistantSkillNames</c>: the skills that only read and are open to MCP); all of them run without asking after the yes.
/// Auditus offers a new reading skill over MCP by itself; it stays off here until the owner accepts it or this list names it.
/// </summary>
public static class AuditusConnection
{
    public const string App = "auditus";

    public static readonly string[] Tools =
    [
        "list_notes", "count_notes", "get_note", "list_failed_messages", "list_bulk_messages", "search_notes", "list_accounts",
        "get_pipeline_status", "get_token_budget", "get_assistant_state", "explain_auditus",
    ];
}
