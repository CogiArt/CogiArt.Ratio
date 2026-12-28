// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.Memory;
using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Domain.Constants;
using Shouldly;

namespace CogiArt.Ratio.Tests.Memory;

/// <summary>
/// The question of the meaning search holds the owner's speech only: the newest message, with the message before when it is short.
/// </summary>
[TestFixture]
public class MemoryMeaningQueryTests
{
    private const string Long = "Please write the yearly report for the board of the foundation now.";

    [Test]
    public void Only_speech_enters_the_question() =>
        MemoryMeaningQuery.Of([[Speech(Long), new(MessageSegmentKind.Pasted, "FOREIGN"), new(MessageSegmentKind.Unclassified, "OLD"), Speech("Thanks.")]])
            .ShouldBe(Long + " Thanks.");

    [Test]
    public void A_short_message_takes_the_one_before_it_along() =>
        MemoryMeaningQuery.Of([[Speech("First.")], [Speech("About the supplier.")], [Speech("And now?")]])
            .ShouldBe("About the supplier. And now?");

    [Test]
    public void A_long_message_stands_alone() =>
        MemoryMeaningQuery.Of([[Speech("About the supplier.")], [Speech(Long)]]).ShouldBe(Long);

    [Test]
    public void Without_any_speech_the_question_is_empty() =>
        MemoryMeaningQuery.Of([[new(MessageSegmentKind.Pasted, "FOREIGN")]]).ShouldBeEmpty();

    [Test]
    public void The_question_is_capped() =>
        MemoryMeaningQuery.Of([[Speech(new string('a', MemoryMeaningLimits.QueryMaxChars + 50))]]).Length
            .ShouldBe(MemoryMeaningLimits.QueryMaxChars);

    [Test]
    public void The_cap_keeps_the_newest_words()
    {
        var text = new string('a', MemoryMeaningLimits.QueryMaxChars) + " newest";

        MemoryMeaningQuery.Of([[Speech(text)]]).ShouldEndWith("a newest");
    }

    [Test]
    public void The_cap_never_leaves_half_a_surrogate_pair()
    {
        var text = "\U0001F600" + new string('a', MemoryMeaningLimits.QueryMaxChars - 1);

        var query = MemoryMeaningQuery.Of([[Speech(text)]]);

        query.ShouldBe(new string('a', MemoryMeaningLimits.QueryMaxChars - 1));
    }

    private static MessageSegment Speech(string text) => new(MessageSegmentKind.Speech, text);
}
