// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Regista.Api.Application.Orchestration;

/// <summary>
/// One message of the conversation as the UI shows it: the owner's request or the assistant's text (never a tool result).
/// </summary>
public sealed record RunMessageView(RunMessageRole Role, string Text);
