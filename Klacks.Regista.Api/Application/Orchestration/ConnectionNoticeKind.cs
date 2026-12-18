// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Regista.Api.Application.Orchestration;

/// <summary>
/// What is missing for the owner's apps: a known app without a connection, a connection switched off, one whose last check failed or
/// whose server changed, one whose tools wait for the owner's review, one without any usable tool, or no usable language model.
/// </summary>
public enum ConnectionNoticeKind
{
    NotConnected = 0,
    Disabled = 1,
    NeedsAttention = 2,
    ToolsAwaitReview = 3,
    NoUsableTools = 4,
    NoModel = 5,
}
