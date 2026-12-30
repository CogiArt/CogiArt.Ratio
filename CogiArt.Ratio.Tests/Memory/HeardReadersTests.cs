// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AboutMe;
using CogiArt.Ratio.Api.Application.AboutMe;
using CogiArt.Ratio.Api.Application.Memory;
using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Application.Reading;
using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Api.Domain.Memory;
using Shouldly;

namespace CogiArt.Ratio.Tests.Memory;

/// <summary>
/// What heard text is to the readers: opened for the selection, the meaning and sentence search, the prefill of "About me" and the pass
/// input; closed for the weekly reading; never named as pasted text by the hint.
/// </summary>
[TestFixture]
public class HeardReadersTests
{
    private const string Atlas = "Atlas";

    private static MessageSegment Heard(string text) => new(MessageSegmentKind.Pasted, text) { Heard = true };

    private static MessageSegment Speech(string text) => new(MessageSegmentKind.Speech, text);

    private static MemoryItem Item() => new() { Id = Guid.NewGuid(), Kind = MemoryKind.Project, Keywords = [Atlas] };

    [Test]
    public void A_heard_keyword_selects_an_item()
    {
        MemorySelection.Select([Item()], [[Heard("what about Atlas")]], 5).Matches.ShouldHaveSingleItem();
    }

    [Test]
    public void The_meaning_search_asks_with_heard_words()
    {
        MemoryMeaningQuery.Of([[Heard("before")], [Speech("typed"), Heard("said")]]).ShouldBe(("typed said", "before typed said"));
    }

    [Test]
    public void The_search_sentence_takes_heard_messages()
    {
        var clock = new ManualTimerClock();
        var sentences = new MemorySearchSentence(new MemorySearchSentencePause(clock), clock, new CapturingLogger<MemorySearchSentence>());

        var input = sentences.Input(
            [[Heard("first")], [Heard("newest")]], SentenceItems.Of(MemoryLimits.SendAllMaxItems + 1), new SentenceModel().Configured);

        input.ShouldBe("Earlier messages:\n1. first\nNewest message:\nnewest");
    }

    [Test]
    public void The_hint_never_calls_heard_text_pasted()
    {
        MemoryPastedHint.AnySkipped([Item()], [Heard("mail about Atlas")], new HashSet<Guid>()).ShouldBeFalse();
    }

    [Test]
    public void The_prefill_of_about_me_reads_heard_words()
    {
        var question = OnboardingQuestions.Current.First(entry => entry.Kind == AboutMeKind.CallName);
        var messages = new[]
        {
            new RunMessageView(RunMessageRole.Assistant, question.Fragment, []),
            new RunMessageView(RunMessageRole.Owner, "Mira", [Heard("Mira")]),
        };

        AboutMePrefillReader.Read(messages, []).CallName.ShouldBe("Mira");
    }

    [Test]
    public void The_weekly_reading_leaves_a_heard_message_out()
    {
        ReadingMessages.TextOf([Speech("I always file in March."), Heard("Every year.")]).ShouldBeEmpty();
    }

    [Test]
    public void The_pass_input_holds_heard_words_as_the_owners_and_they_can_be_quoted()
    {
        var input = MemoryPassInputBuilder.Build([[Heard("earlier words")], [Heard("remember the Atlas date")]], [], []);

        input.Text.ShouldContain("earlier words");
        input.Text.ShouldContain("remember the Atlas date");
        input.Text.ShouldNotContain("pasted text");
        input.HasSpeech.ShouldBeTrue();
        input.HasHeard.ShouldBeTrue();
    }

    [Test]
    public void An_earlier_heard_message_makes_the_pass_input_heard_too()
    {
        MemoryPassInputBuilder.Build([[Heard("earlier words")], [Speech("typed now")]], [], []).HasHeard.ShouldBeTrue();
        MemoryPassInputBuilder.Build([[Speech("typed")]], [], []).HasHeard.ShouldBeFalse();
    }
}
