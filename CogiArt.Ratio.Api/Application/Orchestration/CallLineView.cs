// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// One line about calls in the conversation. It carries no text of the model. Text of a tool result only where the program itself shows
/// it to the owner: the titles of the sources of a search and the official warnings; neither ever goes to a model from here.
/// </summary>
/// <param name="Kind">What happened</param>
/// <param name="App">The connection (app) as the owner named it; empty when no app offers what was asked for</param>
/// <param name="AfterMessage">The number of messages of the run that stand above the line</param>
/// <param name="Sources">The sources a search found, or null</param>
/// <param name="Warnings">The checked list of official warnings, or null</param>
public sealed record CallLineView(
    CallLineKind Kind, string App, int AfterMessage, IReadOnlyList<SearchSource>? Sources = null, OfficialWarnings? Warnings = null);
