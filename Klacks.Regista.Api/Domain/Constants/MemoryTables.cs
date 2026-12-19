// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Regista.Api.Domain.Constants;

/// <summary>
/// The names of Regista's own memory tables and their indexes, and the column type and default of the keywords.
/// </summary>
public static class MemoryTables
{
    public const string Items = "memory_items";
    public const string Candidates = "memory_candidates";
    public const string ItemsOwnerStatusIndex = "ix_memory_items_owner_id_status";
    public const string CandidatesOwnerStatusIndex = "ix_memory_candidates_owner_id_status";
    public const string KeywordsColumnType = "text[]";
    public const string KeywordsDefaultSql = "'{}'::text[]";
}
