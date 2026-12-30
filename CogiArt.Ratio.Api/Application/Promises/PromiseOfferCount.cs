// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.Reading;
using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Api.Domain.Promises;

namespace CogiArt.Ratio.Api.Application.Promises;

/// <summary>The counter of the offers: of the owner's last answers since its beginning, how many said no.</summary>
public static class PromiseOfferCount
{
    /// <param name="lines">The owner's lines</param>
    /// <param name="since">The counter's beginning, or null for all</param>
    public static AnswerCount Of(IEnumerable<Promise> lines, DateTime? since) =>
        AnswerCount.Of(
            lines.Where(line => line.OfferAnswer is not null).Select(line => (line.OfferAnsweredUtc, line.OfferAnswer == PromiseOfferAnswer.No)),
            since, PromiseLimits.CounterRows);
}
