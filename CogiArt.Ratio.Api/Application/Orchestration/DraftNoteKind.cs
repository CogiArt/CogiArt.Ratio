// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>What the owner is told after a <c>create_draft</c> or <c>revise_draft</c> call of Dictor, or after another job tool whose finished draft was withheld.</summary>
public enum DraftNoteKind
{
    Ready = 0,
    AskedBack = 1,
    LookInDictor = 2,
}
