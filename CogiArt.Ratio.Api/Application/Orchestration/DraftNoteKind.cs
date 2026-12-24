// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>What the owner is told after a <c>create_draft</c> call of Dictor.</summary>
public enum DraftNoteKind
{
    Ready = 0,
    AskedBack = 1,
    LookInDictor = 2,
}
