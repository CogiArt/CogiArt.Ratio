// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Regista.Api.Application.Orchestration;

/// <summary>
/// A tool call that waits for the owner's click, as the confirmation card shows it. The arguments are the library's stored arguments
/// of exactly this call (pretty JSON), never text the model wrote about it.
/// </summary>
/// <param name="Id">The waiting call's id (the library's pending id)</param>
/// <param name="ConnectionName">The connection (app) it goes to</param>
/// <param name="ToolName">The tool's name in that app</param>
/// <param name="Title">The tool's accepted title, if any</param>
/// <param name="Arguments">The stored arguments as indented JSON, complete (the library caps their size); invisible format characters
/// are shown as their \u escape</param>
/// <param name="ExpiresUtc">Until when the call can be confirmed</param>
public sealed record PendingConfirmationView(
    Guid Id, string ConnectionName, string ToolName, string? Title, string Arguments, DateTime ExpiresUtc);
