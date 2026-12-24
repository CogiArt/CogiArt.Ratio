// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// The verdict on one tool result: clear, a draft with owner-inserted real values, a draft that was cut before its mark could be read
/// (both from <see cref="InsertedValuesGuard"/>), or a result of Dictor's reading tools without a boolean mark
/// (<see cref="RequiredInsertedMark"/>). Everything but clear is withheld: fail closed.
/// </summary>
public enum DraftValueCheck
{
    Clear = 0,
    InsertedValues = 1,
    Uncheckable = 2,
    MarkMissing = 3,
}
