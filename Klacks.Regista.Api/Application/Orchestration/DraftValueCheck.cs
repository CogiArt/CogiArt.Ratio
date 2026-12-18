// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Regista.Api.Application.Orchestration;

/// <summary>
/// The verdict of <see cref="InsertedValuesGuard"/> on one tool result: clear, a draft with owner-inserted real values, or a draft that
/// was cut before its mark could be read (treated like inserted values: fail closed).
/// </summary>
public enum DraftValueCheck
{
    Clear = 0,
    InsertedValues = 1,
    Uncheckable = 2,
}
