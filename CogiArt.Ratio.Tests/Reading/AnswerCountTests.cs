// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.Reading;
using Shouldly;

namespace CogiArt.Ratio.Tests.Reading;

/// <summary>Which answers of the owner a counter takes: the newest ones after its beginning, in whatever order they come.</summary>
[TestFixture]
public class AnswerCountTests
{
    private static readonly DateTime Start = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    [Test]
    public void Only_the_newest_answers_count()
    {
        (DateTime?, bool)[] answers = [(Start.AddDays(1), true), (Start.AddDays(3), false), (Start.AddDays(2), true)];

        AnswerCount.Of(answers, null, 2).ShouldBe(new AnswerCount(2, 1));
        AnswerCount.Of(answers, null, 10).ShouldBe(new AnswerCount(3, 2));
    }

    [Test]
    public void An_answer_at_the_beginning_or_before_does_not_count()
    {
        (DateTime?, bool)[] answers = [(Start.AddDays(-1), true), (Start, true), (Start.AddTicks(1), true)];

        AnswerCount.Of(answers, Start, 10).ShouldBe(new AnswerCount(1, 1));
    }
}
