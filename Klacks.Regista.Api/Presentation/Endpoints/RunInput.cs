// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Regista.Api.Presentation.Endpoints;

/// <summary>
/// The owner's request: the message and, to continue a conversation, the run it follows.
/// </summary>
public sealed record RunInput(string? Message, Guid? ContinueRunId);
