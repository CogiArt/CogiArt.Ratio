// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Promises;

/// <summary>What the question for today's offer answers.</summary>
/// <param name="Offer">Today's offer, or null for none</param>
public sealed record PromiseOfferResult(PromiseOfferView? Offer);
