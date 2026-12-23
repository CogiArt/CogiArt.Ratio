// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// The stored arguments of a waiting call as the plain card shows them: everything the call passes on, nothing else.
/// </summary>
/// <param name="Template">Which sentences the card uses</param>
/// <param name="Text">The text passed on, with invisible characters revealed (<see cref="InvisibleText"/>)</param>
/// <param name="Form">The wished form of the draft (one of Dictor's template keys), or null when none was named</param>
/// <param name="OrderId">The order whose draft is replaced, or null for a new draft</param>
public sealed record ConfirmationPlain(ConfirmationTemplate Template, string Text, string? Form, string? OrderId);
