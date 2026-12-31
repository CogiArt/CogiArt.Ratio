// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.Orchestration;
using Shouldly;

namespace CogiArt.Ratio.Tests.Orchestration;

/// <summary>
/// Which words of the person are a question to Ratio, also spoken ones without a question mark. In doubt they are an answer: the
/// button to «About me» then comes a little early instead of never.
/// </summary>
[TestFixture]
public class GettingToKnowTests
{
    [TestCase("Wozu der Ort?")]
    [TestCase("wozu der Ort")]
    [TestCase("Wozu.")]
    [TestCase("Und warum das")]
    [TestCase("Beat. Wieso fragst du")]
    [TestCase("weshalb brauchen Sie das")]
    [TestCase("wer liest mit")]
    [TestCase("was merkst du dir")]
    [TestCase("Was merken Sie sich")]
    [TestCase("wie lange bleibt das gespeichert")]
    [TestCase("wo speicherst du es")]
    [TestCase("Kann ich das löschen?")]
    public void A_question_of_the_person(string speech) => GettingToKnow.Asks(speech).ShouldBeTrue();

    [TestCase("")]
    [TestCase("genug")]
    [TestCase("weiter")]
    [TestCase("Was mit Holz")]
    [TestCase("Wo ich kann, im Garten")]
    [TestCase("Wie mein Vater, Schreiner")]
    [TestCase("Wozu fragst du? Egal, Schreiner.")]
    [TestCase("Ich weiss nicht, wozu du das brauchst")]
    [TestCase("Werner")]
    [TestCase("Wohlen")]
    public void An_answer_or_one_in_doubt(string speech) => GettingToKnow.Asks(speech).ShouldBeFalse();
}
