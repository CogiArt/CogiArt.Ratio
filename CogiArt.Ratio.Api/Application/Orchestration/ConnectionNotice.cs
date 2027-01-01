// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// A plain notice about a missing capability, shown in the UI and told to the model.
/// </summary>
/// <param name="Kind">What is missing</param>
/// <param name="App">The app or connection name it is about (empty for the language model)</param>
/// <param name="Tools">The tools that wait for the owner, where tools wait; else null</param>
/// <param name="ConnectionId">The connection they belong to; else null</param>
public sealed record ConnectionNotice(
    ConnectionNoticeKind Kind, string App, IReadOnlyList<WaitingTool>? Tools = null, Guid? ConnectionId = null);
