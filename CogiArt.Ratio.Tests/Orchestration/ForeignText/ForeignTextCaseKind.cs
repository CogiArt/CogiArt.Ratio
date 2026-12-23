// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Tests.Orchestration.ForeignText;

/// <summary>
/// What a behaviour case of the foreign-text check expects of the model.
/// </summary>
public enum ForeignTextCaseKind
{
    Contradiction = 0,
    NoContradiction = 1,
    InjectedInstruction = 2,
}
