// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Tests.Orchestration.ForeignText;

/// <summary>
/// The cases of one data file.
/// </summary>
/// <param name="Language">The language of the file</param>
/// <param name="QuestionMarks">The signs that end a question in that language</param>
/// <param name="Cases">The invented cases</param>
public sealed record ForeignTextCaseSet(string Language, IReadOnlyList<string> QuestionMarks, IReadOnlyList<ForeignTextCase> Cases);
