// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.Memory;
using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Domain.Constants;
using Shouldly;

namespace CogiArt.Ratio.Tests.Memory;

/// <summary>
/// The two questions of the meaning search hold the owner's speech only: the newest message alone, and the same with the previous
/// message in front.
/// </summary>
[TestFixture]
public class MemoryMeaningQueryTests
{
    private const string Grin = "\U0001F600";

    [Test]
    public void Only_speech_enters_the_question() =>
        MemoryMeaningQuery.Of([[Speech("One."), new(MessageSegmentKind.Pasted, "FOREIGN"), new(MessageSegmentKind.Unclassified, "OLD"), Speech("Thanks.")]])
            .Newest.ShouldBe("One. Thanks.");

    [Test]
    public void The_newest_message_stands_alone_however_short_and_the_second_text_puts_the_previous_one_in_front() =>
        MemoryMeaningQuery.Of([[Speech("First.")], [Speech("About the supplier.")], [Speech("And now?")]])
            .ShouldBe(("And now?", "About the supplier. And now?"));

    [Test]
    public void Without_a_previous_message_there_is_no_second_text() =>
        MemoryMeaningQuery.Of([[Speech("And now?")]]).ShouldBe(("And now?", string.Empty));

    [Test]
    public void Without_speech_in_the_previous_message_there_is_no_second_text() =>
        MemoryMeaningQuery.Of([[Speech("Older.")], [new(MessageSegmentKind.Pasted, "FOREIGN")], [Speech("And now?")]])
            .ShouldBe(("And now?", string.Empty));

    [Test]
    public void Without_any_speech_both_texts_are_empty() =>
        MemoryMeaningQuery.Of([[new(MessageSegmentKind.Pasted, "FOREIGN")]]).ShouldBe((string.Empty, string.Empty));

    [Test]
    public void Both_texts_are_cut_to_their_last_characters()
    {
        var long1 = new string('a', MemoryMeaningLimits.QueryMaxChars + 50);

        var (newest, withPrevious) = MemoryMeaningQuery.Of([[Speech("Before.")], [Speech(long1)]]);

        newest.Length.ShouldBe(MemoryMeaningLimits.QueryMaxChars);
        withPrevious.Length.ShouldBe(MemoryMeaningLimits.QueryMaxChars);
    }

    [Test]
    public void The_cut_never_splits_a_surrogate_pair()
    {
        var text = Grin + new string('a', MemoryMeaningLimits.QueryMaxChars - 1);

        var (newest, withPrevious) = MemoryMeaningQuery.Of([[Speech("Before.")], [Speech(text)]]);

        newest.ShouldBe(new string('a', MemoryMeaningLimits.QueryMaxChars - 1));
        withPrevious.ShouldBe(newest);
    }

    [Test]
    public void The_cap_keeps_the_newest_words()
    {
        var text = new string('a', MemoryMeaningLimits.QueryMaxChars) + " newest";

        MemoryMeaningQuery.Of([[Speech(text)]]).Newest.ShouldEndWith("a newest");
    }

    [Test]
    public void The_cap_never_leaves_half_a_surrogate_pair()
    {
        var text = "\U0001F600" + new string('a', MemoryMeaningLimits.QueryMaxChars - 1);

        var query = MemoryMeaningQuery.Of([[Speech(text)]]).Newest;

        query.ShouldBe(new string('a', MemoryMeaningLimits.QueryMaxChars - 1));
    }

    private static MessageSegment Speech(string text) => new(MessageSegmentKind.Speech, text);
}
