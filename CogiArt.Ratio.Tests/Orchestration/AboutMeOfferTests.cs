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
    public void A_skipped_or_declined_question_does_not(string answer) => Offered(JobQuestion, answer).ShouldBeFalse();

    [TestCase(AboutMeKind.Occupation, AboutMeKind.WorkPlace, JobQuestion)]
    [TestCase(AboutMeKind.Hobby, AboutMeKind.Interest, PastimeQuestion)]
    public void One_empty_field_of_the_question_is_enough(AboutMeKind first, AboutMeKind second, string question)
    {
        Offered(question, "Zzwort", first).ShouldBeTrue();
        Offered(question, "Zzwort", second).ShouldBeTrue();
        Offered(question, "Zzwort", first, second).ShouldBeFalse();
    }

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
