// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.Reading;
using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Api.Domain.Promises;

namespace CogiArt.Ratio.Api.Application.Promises;

/// <summary>The counter of the promises: of the last lines the owner ended since its beginning, how many were no promise.</summary>
public static class PromiseCount
{
    /// <param name="lines">The owner's lines</param>
    /// <param name="since">The counter's beginning, or null for all</param>
    public static AnswerCount Of(IEnumerable<Promise> lines, DateTime? since) =>
        AnswerCount.Of(
            lines.Where(line => line.End is not null).Select(line => (line.EndedUtc, line.End == PromiseEnd.NoPromise)),
            since, PromiseLimits.CounterRows);
}
