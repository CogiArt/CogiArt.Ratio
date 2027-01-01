// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// A tool of another app that waits for the owner's acceptance.
/// </summary>
/// <param name="Name">The tool's exact name in that app</param>
/// <param name="Title">What the app calls it, or the name</param>
public sealed record WaitingTool(string Name, string Title);
