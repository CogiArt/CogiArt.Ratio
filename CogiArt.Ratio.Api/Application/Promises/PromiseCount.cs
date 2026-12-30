// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Api.Domain.Promises;

namespace CogiArt.Ratio.Api.Application.Promises;

/// <summary>The counter: of the last lines the owner ended since the counter's beginning, how many were no promise.</summary>
/// <param name="Total">Ended lines that are counted</param>
/// <param name="Wrong">Those among them that were no promise</param>
public sealed record PromiseCount(int Total, int Wrong)
{
    /// <param name="lines">The owner's lines</param>
    /// <param name="since">The counter's beginning, or null for all</param>
    public static PromiseCount Of(IEnumerable<Promise> lines, DateTime? since)
    {
        var last = lines
            .Where(line => line.End is not null && (since is not { } beginning || line.EndedUtc > beginning))
            .OrderByDescending(line => line.EndedUtc)
            .Take(PromiseLimits.CounterRows)
            .ToList();
        return new PromiseCount(last.Count, last.Count(line => line.End == PromiseEnd.NoPromise));
    }
}
