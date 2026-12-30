// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.Promises;
using Shouldly;

namespace CogiArt.Ratio.Tests.Promises;

/// <summary>How often the guard is asked about one line, and when the line is to be kept.</summary>
[TestFixture]
public class PromiseGuardRoundsTests
{
    private const PromiseGuardVerdict Free = PromiseGuardVerdict.Free;
    private const PromiseGuardVerdict Subject = PromiseGuardVerdict.Subject;
    private const PromiseGuardVerdict Unclear = PromiseGuardVerdict.Unclear;

    [TestCase(true, 3, Free, Free, Free)]
    [TestCase(false, 1, Subject, Free, Free)]
    [TestCase(false, 1, Unclear, Free, Free)]
    [TestCase(false, 2, Free, Subject, Free)]
    [TestCase(false, 3, Free, Free, Unclear)]
    public async Task It_stops_at_the_first_answer_that_is_not_free(
        bool kept, int calls, PromiseGuardVerdict first, PromiseGuardVerdict second, PromiseGuardVerdict third)
    {
        var answers = new Queue<PromiseGuardVerdict>([first, second, third]);

        (await PromiseGuardRounds.FreeEveryTimeAsync(_ => Task.FromResult(answers.Dequeue()), CancellationToken.None)).ShouldBe(kept);

        (3 - answers.Count).ShouldBe(calls);
    }
}
