// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// A notice about one writing call of a run as the UI shows it (a card without any button, kept when the run stops).
/// </summary>
/// <param name="Kind">What happened to the call</param>
/// <param name="App">The connection (app) the call went to, as the owner named it</param>
/// <param name="Tool">The tool's name in that app</param>
/// <param name="JobId">The app's job number, when the job's end is unknown</param>
public sealed record CallNoticeView(CallNoticeKind Kind, string App, string Tool, Guid? JobId = null);
