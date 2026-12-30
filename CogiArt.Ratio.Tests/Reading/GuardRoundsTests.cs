// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.Reading;
using Shouldly;

namespace CogiArt.Ratio.Tests.Reading;

/// <summary>How often a guard is asked about one sentence, and when the sentence is to be kept.</summary>
[TestFixture]
public class GuardRoundsTests
{
    [TestCase(true, 3, true, true, true)]
    [TestCase(false, 1, false, true, true)]
    [TestCase(false, 2, true, false, true)]
    [TestCase(false, 3, true, true, false)]
    public async Task It_stops_at_the_first_answer_that_is_not_free(bool kept, int calls, bool first, bool second, bool third)
    {
        var answers = new Queue<bool>([first, second, third]);

        (await GuardRounds.FreeEveryTimeAsync(3, _ => Task.FromResult(answers.Dequeue()), CancellationToken.None)).ShouldBe(kept);

        (3 - answers.Count).ShouldBe(calls);
    }

    [Test]
    public async Task Without_a_single_question_nothing_counts_as_free() =>
        await Should.ThrowAsync<ArgumentOutOfRangeException>(
            GuardRounds.FreeEveryTimeAsync(0, _ => Task.FromResult(true), CancellationToken.None));
}
