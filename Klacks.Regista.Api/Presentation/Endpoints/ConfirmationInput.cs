// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Regista.Api.Presentation.Endpoints;

/// <summary>
/// The body of the owner's confirmation route: approve or decline.
/// </summary>
public sealed record ConfirmationInput(ConfirmationDecision? Decision);
