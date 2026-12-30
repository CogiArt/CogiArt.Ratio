// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Domain.Promises;

namespace CogiArt.Ratio.Api.Application.Promises;

/// <summary>The body of the owner's answer to the offer.</summary>
/// <param name="Answer">Only No is taken; a yes is the run that asks for help</param>
public sealed record PromiseOfferAnswerInput(PromiseOfferAnswer? Answer);
