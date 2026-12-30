// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Reading;

/// <summary>A counter: of the owner's last answers since its beginning, how many said that the reading was wrong.</summary>
/// <param name="Total">Answers that are counted</param>
/// <param name="Wrong">Those among them that said it was wrong</param>
public sealed record AnswerCount(int Total, int Wrong)
{
    /// <param name="answers">The owner's answers: when each was given and whether it said wrong</param>
    /// <param name="since">The counter's beginning, or null for all</param>
    /// <param name="last">How many of the newest answers count</param>
    public static AnswerCount Of(IEnumerable<(DateTime? AnsweredUtc, bool Wrong)> answers, DateTime? since, int last)
    {
        var counted = answers
            .Where(answer => since is not { } beginning || answer.AnsweredUtc > beginning)
            .OrderByDescending(answer => answer.AnsweredUtc)
            .Take(last)
            .ToList();
        return new AnswerCount(counted.Count, counted.Count(answer => answer.Wrong));
    }
}
