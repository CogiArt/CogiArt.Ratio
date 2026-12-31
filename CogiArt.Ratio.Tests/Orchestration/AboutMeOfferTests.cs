// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AboutMe;
using CogiArt.Ratio.Api.Application.AboutMe;
using CogiArt.Ratio.Api.Application.Orchestration;
using Shouldly;

namespace CogiArt.Ratio.Tests.Orchestration;

/// <summary>
/// The offer of the card «About me» after the questions about job and pastime: an answer counts while one of its fields is still empty,
/// a skipped or declined question does not.
/// </summary>
[TestFixture]
public class AboutMeOfferTests
{
    private const string JobQuestion = "Was machst du beruflich, oder was hast du früher gemacht?";
    private const string FormalJobQuestion = "Was machen Sie beruflich, oder was haben Sie früher gemacht?";
    private const string PastimeQuestion = "Und womit verbringst du deine Zeit am liebsten?";

    [TestCase(JobQuestion, "Gärtner")]
    [TestCase(FormalJobQuestion, "Ich bin pensioniert, früher war ich Gärtner.")]
    [TestCase(JobQuestion, "Ich arbeite nicht mehr, früher war ich Gärtner.")]
    [TestCase(PastimeQuestion, "Wandern")]
    public void An_answered_question_offers_the_card(string question, string answer) => Offered(question, answer).ShouldBeTrue();

    [TestCase("weiter")]
    [TestCase("Weiter, bitte.")]
    [TestCase("genug")]
    [TestCase("Nein")]
    [TestCase("Nein, danke.")]
    [TestCase("Das möchte ich nicht sagen.")]
    [TestCase("Wozu?")]
    [TestCase("Das reicht.")]
    [TestCase("Nächste Frage.")]
    [TestCase("Das ist privat.")]
    [TestCase("Das geht dich nichts an.")]
    [TestCase("Das geht Sie nichts an.")]
    [TestCase("Überspringen wir.")]
    [TestCase("Genug Fragen.")]
    [TestCase("Hör auf.")]
    [TestCase("Schluss.")]
    [TestCase("Rien.")]
    [TestCase("Niente.")]
    public void A_skipped_or_declined_question_does_not(string answer) => Offered(JobQuestion, answer).ShouldBeFalse();

    [Test]
    public void A_long_run_of_skipping_words_is_read_at_once()
    {
        var answer = "ja" + string.Concat(Enumerable.Repeat(" danke", 26)) + " Zzwort";
        var watch = System.Diagnostics.Stopwatch.StartNew();

        Offered(JobQuestion, answer).ShouldBeTrue();

        watch.Elapsed.ShouldBeLessThan(TimeSpan.FromSeconds(2));
    }

    [Test]
    public void The_question_about_the_job_offers_only_while_the_job_is_empty()
    {
        Offered(JobQuestion, "Zzwort", AboutMeKind.WorkPlace).ShouldBeTrue();
        Offered(JobQuestion, "Zzwort", AboutMeKind.Occupation).ShouldBeFalse();
    }

    [Test]
    public void The_question_about_pastimes_offers_only_while_pastimes_and_subjects_are_empty()
    {
        Offered(PastimeQuestion, "Zzwort").ShouldBeTrue();
        Offered(PastimeQuestion, "Zzwort", AboutMeKind.Hobby).ShouldBeFalse();
        Offered(PastimeQuestion, "Zzwort", AboutMeKind.Interest).ShouldBeFalse();
    }

    [TestCase(JobQuestion, "Das ist ein grosser Verlust. Die Fragen lassen wir. Womit kann ich helfen?")]
    [TestCase(FormalJobQuestion, "Die Fragen lassen wir. Womit kann ich Ihnen helfen?")]
    public void An_answer_after_which_the_questions_stop_offers_nothing(string question, string reply) =>
        AboutMeOffer.Adds(
            [.. Conversation(question, "Zzschweres"), new(RunMessageRole.Assistant, reply, [])], [], [],
            new AboutMeDetails(new Dictionary<AboutMeKind, IReadOnlyList<string>>())).ShouldBeFalse();

    [Test]
    public void A_house_that_cannot_be_asked_offers_nothing() =>
        AboutMeOffer.Adds(Conversation(JobQuestion, "Gärtner"), [], [], new AboutMeDetails(
            new Dictionary<AboutMeKind, IReadOnlyList<string>>(), unreachable: true)).ShouldBeFalse();

    private static bool Offered(string question, string answer, params AboutMeKind[] held) => AboutMeOffer.Adds(
        Conversation(question, answer), [], [],
        new AboutMeDetails(held.ToDictionary(kind => kind, _ => (IReadOnlyList<string>)["held"])));

    private static RunMessageView[] Conversation(string question, string answer) =>
    [
        new(RunMessageRole.Assistant, question, []),
        new(RunMessageRole.Owner, answer, [new MessageSegment(MessageSegmentKind.Speech, answer)]),
    ];
}
