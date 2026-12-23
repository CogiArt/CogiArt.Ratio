// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// What is missing for the owner's apps: a known app without a connection, a connection switched off, one that did not answer the last
/// check, one whose last check failed otherwise or whose server changed, one whose tools wait for the owner's review, one without any usable tool, or no usable language model.
/// </summary>
public enum ConnectionNoticeKind
{
    NotConnected = 0,
    Disabled = 1,
    NeedsAttention = 2,
    ToolsAwaitReview = 3,
    NoUsableTools = 4,
    NoModel = 5,
    NotReachable = 6,
}
