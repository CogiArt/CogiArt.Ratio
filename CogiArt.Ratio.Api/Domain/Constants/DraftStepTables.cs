// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Domain.Constants;

/// <summary>The name of the table of the steps on Dictor's drafts and of its index.</summary>
public static class DraftStepTables
{
    public const string Steps = "dictor_draft_steps";
    public const string OwnerOrderIndex = "ix_dictor_draft_steps_owner_id_order_id";
}
