// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Domain.Memory;
using Shouldly;

namespace CogiArt.Ratio.Tests.Orchestration;

/// <summary>
/// Where the getting to know stands, read from Ratio's words alone: whatever the person says in between, it is under way until the closing
/// words, until Ratio leaves the questions, or until it replied three times without asking on.
/// </summary>
[TestFixture]
public class GettingToKnowTests
{
    private const string Question = "Wo wohnst du? Postleitzahl, Ort und Land genügen.";
    private const string Closing = "Danke, Zzmira. Wenn dich an meiner Art etwas stört, sag es einfach.";
    private const string FormalClosing = "Danke. Wenn Sie an meiner Art etwas stört, sagen Sie es einfach.";
    private const string Stopping = "Das ist ein grosser Verlust. Die Fragen lassen wir. Womit kann ich helfen?";
    private const string Reply = "Es geht auch ohne.";

    [TestCase("wofür brauchst du das")]
    [TestCase("kann ich das löschen")]
    [TestCase("was passiert mit meinen Daten")]
    [TestCase("Thun wozu eigentlich")]
    public void After_one_reply_to_whatever_the_person_said_it_is_under_way(string said) =>
        State(Question, said, Reply).ShouldBe(GettingToKnowState.UnderWay);

    [Test]
    public void A_yes_to_the_offer_after_who_are_you_does_not_end_it() =>
        State(Question, "Wer bist du?", "Ich bin ein Programm. Soll ich dir das Wetter von heute sagen?", "ja", "Sonnig.").ShouldBe(GettingToKnowState.UnderWay);

    [TestCase(Closing)]
    [TestCase(FormalClosing)]
    public void The_closing_words_end_it_and_it_stays_ended(string closing)
    {
        State(Question, "genug", closing).ShouldBe(GettingToKnowState.Ended);
        State(Question, "genug", closing, "Wie wird das Wetter?", "Sonnig.").ShouldBe(GettingToKnowState.Ended);
    }

    [Test]
    public void Left_questions_stay_left_until_a_fixed_question_comes_again()
    {
        State(Question, "Zzschweres", Stopping).ShouldBe(GettingToKnowState.Stopped);
        State(Question, "Zzschweres", Stopping, "a", Reply, "b", Reply, "c", Reply, "d", Closing).ShouldBe(GettingToKnowState.Stopped);
        State(Question, "Zzschweres", Stopping, "Lern mich kennen", Question).ShouldBe(GettingToKnowState.UnderWay);
        State(Question, "Zzschweres", Stopping, "Lern mich kennen", Question, "genug", Closing).ShouldBe(GettingToKnowState.Ended);
    }

    [Test]
    public void Without_the_closing_words_the_third_reply_ends_it()
    {
        State(Question, "a", Reply, "b", Reply).ShouldBe(GettingToKnowState.UnderWay);
        State(Question, "a", Reply, "b", Reply, "c", Reply).ShouldBe(GettingToKnowState.Ended);
        State(Question, "a", Reply, "b", Reply, "c", Question).ShouldBe(GettingToKnowState.UnderWay);
    }

    [Test]
    public void Several_messages_of_one_answer_are_one_reply() =>
        GettingToKnow.StateOf([Ratio(Question), Person("a"), Ratio(Reply), Ratio(Reply), Ratio(Reply)]).ShouldBe(GettingToKnowState.UnderWay);

    [Test]
    public void An_answer_without_a_reply_leaves_the_question_open() => State(Question, "Thun").ShouldBe(GettingToKnowState.UnderWay);

    [Test]
    public void Without_a_fixed_question_there_is_none() => State("Guten Tag.", "Hallo", Reply, "a", Reply, "b", Reply).ShouldBe(GettingToKnowState.None);

    [Test]
    public void Job_and_pastime_count_as_asked_until_the_getting_to_know_is_over()
    {
        const string job = "Was machst du beruflich, oder was hast du früher gemacht?";
        const string pastime = "Und womit verbringst du deine Zeit am liebsten?";

        Asked(Question, "Gärtner", job).ShouldBeEmpty();
        Asked(job, "Wozu?", Reply, "Gärtner", pastime).ShouldBe([AboutOwnerField.Occupation]);
        Asked(job, "Gärtner", pastime, "Wandern", Closing).ShouldBe([AboutOwnerField.Occupation, AboutOwnerField.Hobby]);
        Asked(job, "genug", Closing, "Ich bin Gärtner", Reply).ShouldBeEmpty();
        Asked(job, "Zzschweres", Stopping).ShouldBeEmpty();
        Asked(job, "genug", Closing, "Lern mich kennen", Question, "Gärtner", Reply).ShouldBeEmpty();
        GettingToKnow.AskedFields([]).ShouldBeEmpty();
    }

    // Ratio and the person take turns, Ratio first.
    private static GettingToKnowState State(params string[] turns) =>
        GettingToKnow.StateOf(turns.Select((text, index) => index % 2 == 0 ? Ratio(text) : Person(text)).ToList());

    private static IReadOnlyList<AboutOwnerField> Asked(params string[] turns) =>
        GettingToKnow.AskedFields(turns.Select((text, index) => index % 2 == 0 ? Ratio(text) : Person(text)).ToList());

    private static RunMessageView Ratio(string text) => new(RunMessageRole.Assistant, text, []);

    private static RunMessageView Person(string text) => new(RunMessageRole.Owner, text, [new MessageSegment(MessageSegmentKind.Speech, text)]);
}
