// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Regista.Api.Application.Orchestration;

/// <summary>
/// An item that was active in a run, so the owner can see why Regista acted as it did.
/// </summary>
/// <param name="Id">The item</param>
/// <param name="Text">Its sentence as it stood in the system prompt</param>
/// <param name="OriginQuote">The owner's original sentence it came from</param>
public sealed record ActiveItemView(Guid Id, string Text, string OriginQuote);
