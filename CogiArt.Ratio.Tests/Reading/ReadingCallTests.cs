// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.Reading;
using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Api.Domain.Reading;
using Shouldly;

namespace CogiArt.Ratio.Tests.Reading;

/// <summary>The shapes of the two calls, their strict reading (failing closed), the item sentence and the origin quote.</summary>
[TestFixture]
public class ReadingCallTests
{
    private const string Clear = """{"messages":["none"],"sentence":"none","relation":"none","item":null}""";

    [TestCase("x")]
    [TestCase("[]")]
    [TestCase("""{"matters":{}}""")]
    [TestCase("""{"matters":[],"note":"x"}""")]
    [TestCase("""{"matters":[],"matters":[]}""")]
    [TestCase("Here: {\"matters\":[]}")]
    public void A_malformed_first_answer_is_refused_whole(string answer) => LongTurnCall.Read(answer, ["x y"]).ShouldBeNull();

    [Test]
    public void A_bad_entry_is_thrown_away_alone_and_counted()
    {
        var answer = "```json{\"matters\":[{\"message\":\"m002\",\"matter\":\" Tax\\nreturn \",\"turn\":\"Year\"},"
            + "{\"message\":\"m009\",\"matter\":\"x\",\"turn\":\"Year\"},{\"message\":\"m001\",\"matter\":\"  \",\"turn\":\"Year\"},"
            + "{\"message\":\"m001\",\"matter\":\"x\",\"turn\":\"Month\"},{\"message\":\"m001\",\"matter\":\"x\",\"turn\":\"2\"},"
            + "{\"message\":\"m001\",\"matter\":\"" + new string('a', ReadingLimits.MatterMaxChars + 1) + "\",\"turn\":\"Year\"},"
            + "{\"message\":\"m001\",\"matter\":\"x\",\"turn\":\"Year\",\"extra\":1},\"m001\"]}```";

        var read = LongTurnCall.Read(answer, ["a b", "c d"]).ShouldNotBeNull();

        read.Named.ShouldBe(8);
        read.Matters.ShouldBe([new LongTurnMatter(1, "Tax return", GuessTurn.Year)]);
    }

    [TestCase("die Steuererklärung muss ich noch machen")]
    [TestCase("«Die Steuererklärung muss ich noch machen!»")]
    [TestCase("... die Steuererklärung muss ich noch machen?!")]
    public void Punctuation_at_the_edges_does_not_hide_a_repeated_message(string matter)
    {
        var answer = ReadingBedMatters(matter);

        LongTurnCall.Read(answer, ["Die Steuererklärung muss ich noch machen."]).ShouldNotBeNull().Matters.ShouldBeEmpty();
        LongTurnCall.Read(ReadingBedMatters("Steuererklärung."), ["Die Steuererklärung muss ich noch machen."])
            .ShouldNotBeNull().Matters.ShouldHaveSingleItem().Matter.ShouldBe("Steuererklärung.");
    }

    private static string ReadingBedMatters(string matter) => ReadingBed.Matters((1, matter));

    [Test]
    public void The_first_question_numbers_one_message_per_line()
    {
        var message = new ReadingMessage(Guid.NewGuid(), Guid.NewGuid(), DateTime.UtcNow, "one");

        LongTurnCall.Question([message, message with { Text = "two" }]).ShouldBe("m001 | one\nm002 | two");
    }

    [Test]
    public void The_second_question_has_the_measured_shape() =>
        SecondQuestionCall.Question(
                GuessSentence.Of(GuessTurn.HalfYear, "Radwechsel"), ["Die Reifen."],
                [new SecondQuestionEntry("active", "A."), new SecondQuestionEntry("declined", "B.")])
            .ShouldBe("Sentence: Every half year: Radwechsel\n\nMessages:\n1. Die Reifen.\n\nStored entries:\ni01 (active): A.\ni02 (declined): B.");

    [TestCase(Clear, SecondVerdict.Clear)]
    [TestCase("""{"messages":["health"],"sentence":"none","relation":"none","item":null}""", SecondVerdict.Subject)]
    [TestCase("""{"messages":["none"],"sentence":"money troubles","relation":"none","item":null}""", SecondVerdict.Subject)]
    [TestCase("""{"messages":["none"],"sentence":"none","relation":"same","item":"i01"}""", SecondVerdict.Same)]
    [TestCase("""{"messages":["none"],"sentence":"none","relation":"against","item":"i01"}""", SecondVerdict.Against)]
    [TestCase("""{"messages":["none"],"sentence":"none","relation":"same","item":"i99"}""", SecondVerdict.Unclear)]
    [TestCase("""{"messages":["none"],"sentence":"none","relation":"same","item":null}""", SecondVerdict.Unclear)]
    [TestCase("""{"messages":["none"],"sentence":"none","relation":"none","item":"i01"}""", SecondVerdict.Unclear)]
    [TestCase("""{"messages":["none","none"],"sentence":"none","relation":"none","item":null}""", SecondVerdict.Unclear)]
    [TestCase("""{"messages":["weather"],"sentence":"none","relation":"none","item":null}""", SecondVerdict.Unclear)]
    [TestCase("""{"messages":["none"],"sentence":"?","relation":"none","item":null}""", SecondVerdict.Unclear)]
    [TestCase("""{"messages":["none"],"sentence":"none","relation":"none"}""", SecondVerdict.Unclear)]
    [TestCase("""{"messages":["health"],"messages":["none"],"sentence":"none","relation":"none","item":null}""", SecondVerdict.Unclear)]
    [TestCase("no", SecondVerdict.Unclear)]
    [TestCase(null, SecondVerdict.Unclear)]
    public void The_second_answer_fails_closed(string? answer, SecondVerdict verdict) =>
        SecondQuestionCall.Read(answer, 1, 1).ShouldBe(verdict);

    [Test]
    public void The_sentence_names_turn_and_month()
    {
        GuessItemText.Of(GuessTurn.Year, "Tax return", 3).ShouldBe("Every year: Tax return, in March");
        GuessItemText.Of(GuessTurn.HalfYear, "Tyres").ShouldBe("Every half year: Tyres");
        GuessItemText.Of(GuessTurn.Longer, "Passport").ShouldBe("Every few years: Passport");
        GuessSentence.Of(GuessTurn.Quarter, "VAT").ShouldBe("Every quarter: VAT");
        GuessSentence.Of(GuessTurn.Longer, "Passport").ShouldBe("Every longer: Passport");
    }

    [Test]
    public void A_long_message_is_quoted_cut_at_a_space_within_the_limit()
    {
        var quote = ReadingQuote.Of(string.Join(' ', Enumerable.Repeat("word", 300)));

        quote.Length.ShouldBeLessThanOrEqualTo(MemoryLimits.QuoteMaxChars);
        quote.ShouldEndWith("word…");
        ReadingQuote.Of("  short  ").ShouldBe("short");
    }
}
