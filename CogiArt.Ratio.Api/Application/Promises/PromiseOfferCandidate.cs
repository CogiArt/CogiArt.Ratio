// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Promises;

/// <summary>An open line as the choice of the day's offer sees it.</summary>
/// <param name="Id">The line</param>
/// <param name="DueOn">The day it is due, or null</param>
/// <param name="SaidUtc">When the owner said it</param>
/// <param name="Offered">Whether it was asked about already</param>
/// <param name="Answered">Whether that offer was answered</param>
public sealed record PromiseOfferCandidate(Guid Id, DateOnly? DueOn, DateTime SaidUtc, bool Offered, bool Answered);
