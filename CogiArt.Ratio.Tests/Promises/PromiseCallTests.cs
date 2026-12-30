// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using CogiArt.Ratio.Api.Application.Promises;
using CogiArt.Ratio.Api.Application.Reading;
using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Tests.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;

namespace CogiArt.Ratio.Tests.Promises;

/// <summary>The shapes of the two calls and their strict reading (failing closed).</summary>
[TestFixture]
public class PromiseCallTests
{
    private const string Text = "Well, I will  send the file to Anna tomorrow.";
    private const string Quote = "I will send the file";
    private static readonly TimeZoneInfo Zurich = TimeZoneInfo.FindSystemTimeZoneById("Europe/Zurich");

    /// <summary>30.12. late in UTC, already 31.12. in Zurich.</summary>
    private static readonly DateTime SentUtc = new(2026, 12, 30, 23, 30, 0, DateTimeKind.Utc);

    [Test]
    public void The_finder_is_told_the_local_day_of_sending() =>
        PromiseFindCall.Question(SentUtc, Zurich, "I will send it tomorrow.")
            .ShouldBe("Today is Thursday, 2026-12-31.\n\nMessage:\nI will send it tomorrow.");

    [Test]
    public void The_guard_gets_the_matter_and_the_words_with_collapsed_spaces() =>
        PromiseGuardCall.Question("Send the file", "send   it\ntomorrow")
            .ShouldBe("Matter: Send the file\nThe owner's words: send it tomorrow");

    [Test]
    public async Task Both_calls_are_one_system_and_one_user_message_with_their_own_output_cap()
    {
        var model = new SentenceModel();
        var scopes = new ServiceCollection().BuildServiceProvider().GetRequiredService<IServiceScopeFactory>();
        var reading = new ReadingModel(scopes, TimeProvider.System, NullLogger<ReadingModel>.Instance);

        await PromiseFindCall.AskAsync(reading, model.Configured, SentUtc, Zurich, Text, CancellationToken.None);
        await PromiseGuardCall.AskAsync(reading, model.Configured, new PromiseLine(Quote, "Send the file", null), CancellationToken.None);

        model.Requests.Select(request => (request.SystemPrompt, request.Message)).ShouldBe(
        [
            (PromiseInstructions.Find, PromiseFindCall.Question(SentUtc, Zurich, Text)),
            (PromiseInstructions.Guard, PromiseGuardCall.Question("Send the file", Quote)),
        ]);
        model.Requests.ShouldAllBe(request => request.MaxTokens == 4_000
            && request.ConversationHistory.Count == 0 && request.AvailableFunctions.Count == 0);
        PromiseLimits.TimeoutSeconds.ShouldBe(120);
    }

    [TestCase("""{"promises":[]}""")]
    [TestCase("```json\n{\"promises\":[]}\n```")]
    public void An_empty_list_is_read_as_nothing_found(string answer) => Read(answer).ShouldNotBeNull().Lines.ShouldBeEmpty();

    [TestCase(null)]
    [TestCase("x")]
    [TestCase("""{"promises":{}}""")]
    [TestCase("""{"promises":[],"note":"x"}""")]
    [TestCase("""{"promises":[],"promises":[]}""")]
    [TestCase("""{"promises":["x"]}""")]
    [TestCase("""{"promises":[{"quote":"I will","what":"x"}]}""")]
    [TestCase("""{"promises":[{"quote":"I will","what":"x","due":null,"extra":1}]}""")]
    [TestCase("""{"promises":[{"quote":"I will","what":"x","date":null}]}""")]
    [TestCase("""{"promises":[{"quote":"I will","what":" ","due":null}]}""")]
    [TestCase("""{"promises":[{"quote":"","what":"x","due":null}]}""")]
    [TestCase("""{"promises":[{"quote":"I will","what":"x","due":"tomorrow"}]}""")]
    [TestCase("""{"promises":[{"quote":"I will","what":"x","due":"null"}]}""")]
    [TestCase("""{"promises":[{"quote":"I will","what":"x","due":"2027-02-30"}]}""")]
    [TestCase("""{"promises":[{"quote":"I will","what":"x","due":20270101}]}""")]
    [TestCase("""{"promises":[{"quote":"I will","what":"x","due":null},{"quote":"I will","what":"x","due":"soon"}]}""")]
    public void An_answer_of_another_shape_cannot_be_read(string? answer) => Read(answer).ShouldBeNull();

    [Test]
    public void A_quote_that_is_not_in_the_message_drops_only_its_line()
    {
        var read = Read(Answer(("I will post it", "Post it", null), (Quote, "Send the file", null))).ShouldNotBeNull();

        read.Named.ShouldBe(2);
        read.Lines.ShouldBe([new PromiseLine(Quote, "Send the file", null)]);
    }

    [TestCase("2026-12-30", null)]
    [TestCase("2026-12-31", "2026-12-31")]
    [TestCase("2027-01-04", "2027-01-04")]
    public void A_day_before_the_day_of_sending_is_no_day(string due, string? kept) =>
        Read(Answer((Quote, "Send the file", due))).ShouldNotBeNull().Lines.ShouldHaveSingleItem()
            .DueOn.ShouldBe(kept is null ? null : DateOnly.ParseExact(kept, "yyyy-MM-dd", null));

    [Test]
    public void The_matter_is_cut_to_ten_words_and_a_line_still_too_long_is_dropped()
    {
        var tooLong = new string('a', PromiseLimits.MatterMaxChars + 1);

        var read = Read(Answer((Quote, "1 2 3  4 5 6\n7 8 9 10 11 12", null), (Quote, tooLong, null))).ShouldNotBeNull();

        read.Lines.ShouldHaveSingleItem().Matter.ShouldBe("1 2 3 4 5 6 7 8 9 10");
    }

    [TestCase("""{"subjects":[]}""", PromiseGuardVerdict.Free)]
    [TestCase("""{"subjects":["none"]}""", PromiseGuardVerdict.Free)]
    [TestCase("```json{\"subjects\":[]}```", PromiseGuardVerdict.Free)]
    [TestCase("""{"subjects":["health"]}""", PromiseGuardVerdict.Subject)]
    [TestCase("""{"subjects":["love life","money troubles"]}""", PromiseGuardVerdict.Subject)]
    [TestCase("""{"subjects":["faith","politics","origin"]}""", PromiseGuardVerdict.Subject)]
    [TestCase("""{"subjects":["sport"]}""", PromiseGuardVerdict.Unclear)]
    [TestCase("""{"subjects":["none","none"]}""", PromiseGuardVerdict.Unclear)]
    [TestCase("""{"subjects":["none","health"]}""", PromiseGuardVerdict.Unclear)]
    [TestCase("""{"subjects":[1]}""", PromiseGuardVerdict.Unclear)]
    [TestCase("""{"subjects":"none"}""", PromiseGuardVerdict.Unclear)]
    [TestCase("""{"subjects":[],"note":"x"}""", PromiseGuardVerdict.Unclear)]
    [TestCase("""{"subjects":["health"],"subjects":[]}""", PromiseGuardVerdict.Unclear)]
    [TestCase("{}", PromiseGuardVerdict.Unclear)]
    [TestCase("no", PromiseGuardVerdict.Unclear)]
    [TestCase(null, PromiseGuardVerdict.Unclear)]
    public void The_guard_answer_fails_closed(string? answer, PromiseGuardVerdict verdict) =>
        PromiseGuardCall.Read(answer).ShouldBe(verdict);

    private static PromiseFindAnswer? Read(string? answer) => PromiseFindCall.Read(answer, SentUtc, Zurich, Text);

    private static string Answer(params (string Quote, string What, string? Due)[] lines) =>
        JsonSerializer.Serialize(
            new { promises = lines.Select(line => new { quote = line.Quote, what = line.What, due = line.Due }) });
}
