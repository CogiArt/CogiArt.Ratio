// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Promises;

/// <summary>The offer of help as the page shows it.</summary>
/// <param name="PromiseId">The line</param>
/// <param name="Matter">The matter</param>
/// <param name="DueOn">The day it is due, or null</param>
/// <param name="SaidUtc">When the owner said it</param>
/// <param name="Quote">The owner's words, or null for a kept line</param>
public sealed record PromiseOfferView(Guid PromiseId, string Matter, DateOnly? DueOn, DateTime SaidUtc, string? Quote);
