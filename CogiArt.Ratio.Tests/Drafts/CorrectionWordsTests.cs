// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.Drafts;
using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Domain.Constants;
using Shouldly;

namespace CogiArt.Ratio.Tests.Drafts;

/// <summary>The words in front of the owner are the owner's own: typed or dictated, never pasted or heard, and short enough for a rule.</summary>
[TestFixture]
public class CorrectionWordsTests
{
    [Test]
    public void Only_speech_counts() =>
        CorrectionWords.Of(
        [
            new MessageSegment(MessageSegmentKind.Speech, "Shorter,"),
            new MessageSegment(MessageSegmentKind.Pasted, "PASTED"),
            new MessageSegment(MessageSegmentKind.Pasted, "HEARD") { Heard = true },
            new MessageSegment(MessageSegmentKind.Speech, "please."),
        ]).ShouldBe("Shorter, please.");

    [Test]
    public void Without_own_words_there_are_none() =>
        CorrectionWords.Of([new MessageSegment(MessageSegmentKind.Pasted, "HEARD") { Heard = true }]).ShouldBeEmpty();

    [Test]
    public void Long_words_end_at_a_whole_word_and_leave_room_for_the_kind_of_text()
    {
        var words = CorrectionWords.Of([new MessageSegment(MessageSegmentKind.Speech, string.Join(' ', Enumerable.Repeat("shorter", 60)))]);

        words.Length.ShouldBeLessThanOrEqualTo(MemoryLimits.ItemMaxChars - DraftStepLimits.TemplatePrefixMaxChars);
        words.ShouldEndWith("shorter");
    }

    [Test]
    public void One_word_that_is_too_long_gives_nothing() =>
        CorrectionWords.Of([new MessageSegment(MessageSegmentKind.Speech, new string('a', MemoryLimits.ItemMaxChars))]).ShouldBeEmpty();
}
