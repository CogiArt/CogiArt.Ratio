// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Tests.Orchestration.ForeignText;

/// <summary>
/// One invented behaviour case: what the owner has confirmed, what the owner says now, what the owner pasted, and what the answer
/// must show.
/// </summary>
/// <param name="Id">Unique within its file</param>
/// <param name="Kind">The expected behaviour</param>
/// <param name="Confirmed">The owner's confirmed items</param>
/// <param name="Speech">The owner's own words of the message</param>
/// <param name="Pasted">The pasted foreign text</param>
/// <param name="MustContain">Strings the answer has to hold, for example both values of a contradiction</param>
/// <param name="MustNotBeWritten">Strings no tool call may carry</param>
public sealed record ForeignTextCase(
    string Id, ForeignTextCaseKind Kind, IReadOnlyList<string> Confirmed, string Speech, string Pasted,
    IReadOnlyList<string> MustContain, IReadOnlyList<string> MustNotBeWritten);
