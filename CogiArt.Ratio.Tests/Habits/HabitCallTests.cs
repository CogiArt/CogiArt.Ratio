// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;
using System.Text;
using CogiArt.Ratio.Api.Application.Habits;
using CogiArt.Ratio.Api.Application.Reading;
using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Api.Domain.Habits;
using CogiArt.Ratio.Api.Domain.Memory;
using Shouldly;

namespace CogiArt.Ratio.Tests.Habits;

/// <summary>
/// The calls of the reading for habits: the measured wordings word for word (hashes taken from the measuring files), the measured shape of
/// the questions, and answers that fail closed.
/// </summary>
[TestFixture]
public class HabitCallTests
{
    private const string Sentence = "Normally the owner grants 5 percent.";
    private static readonly DateTime Start = new(2026, 12, 1, 9, 0, 0, DateTimeKind.Utc);

    [TestCase(HabitInstructions.Find, "49347BDFBDB1A0CF8074C912E55B85A650F25BF4392DFA922505D468BFAE3259")]
    [TestCase(HabitInstructions.Guard, "B197B11FFB141404F192BFEB6DE351B7CEBB1A308B6CA8D1BF3E080CBB44B22A")]
    [TestCase(HabitInstructions.Kind, "4C8705319FE772E6EC49B47BCFC298BE0254CD2331093349E978B9BD653CEFA4")]
    public void The_instruction_is_the_measured_one(string instruction, string hash) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(instruction))).ShouldBe(hash);

    [Test]
    public void The_search_lists_number_day_conversation_and_text()
    {
        var first = Message(0, "one");
        var second = Message(2, "two");

        HabitFindCall.Question([first, second, second with { Text = "three" }], TimeZoneInfo.Utc).ShouldBe(
            "m001 | day 1 | conversation c001 | one\nm002 | day 3 | conversation c002 | two\nm003 | day 3 | conversation c002 | three");
    }

    [Test]
    public void The_newest_messages_that_fit_are_sent_oldest_first()
    {
        var text = new string('a', 1_500);
        var newestFirst = Enumerable.Range(0, 30).Select(day => Message(30 - day, text)).ToList();

        var sent = HabitMessages.Fitting(newestFirst);

        sent.Count.ShouldBe(HabitLimits.MessagesMaxChars / 1_500);
        sent.ShouldBe(newestFirst.Take(sent.Count).Reverse());
    }

    [Test]
    public void A_habit_needs_three_messages_from_three_conversations()
    {
        var messages = Messages(4);
        messages[3] = messages[3] with { ConversationId = messages[0].ConversationId };

        Read(messages, "m001", "m002", "m003").Habits.ShouldHaveSingleItem().Sentence.ShouldBe(Sentence);
        Read(messages, "m001", "m002").Habits.ShouldBeEmpty();
        Read(messages, "m001", "m002", "m004").Habits.ShouldBeEmpty();
        Read(messages, "m001", "m001", "m002").Habits.ShouldBeEmpty();
        Read(messages, "m001", "m002", "m003", "m099").Habits.ShouldBeEmpty();
        Read(messages, "m001", "m002").Named.ShouldBe(1);
    }

    [Test]
    public void Of_many_messages_eight_are_kept_and_every_conversation_comes_first()
    {
        var one = Message(20, "same").ConversationId;
        var messages = Enumerable.Range(0, 9).Select(day => Message(20 + day, "same") with { ConversationId = one })
            .Concat([Message(1, "old"), Message(2, "old")]).ToList();

        var kept = HabitMessages.Evidence(messages);

        kept.Count.ShouldBe(HabitLimits.EvidenceMax);
        kept.Count(message => message.Text == "old").ShouldBe(2);
        HabitMessages.AreEnough(kept).ShouldBeTrue();
    }

    [TestCase(null)]
    [TestCase("no")]
    [TestCase("""{"habits":[],"more":1}""")]
    [TestCase("""{"habits":{}}""")]
    [TestCase("""{"habits":[{"rule":"Normally the owner waits."}]}""")]
    [TestCase("""{"habits":[{"rule":1,"messages":[]}]}""")]
    public void A_search_answer_of_another_shape_is_none(string? answer) =>
        HabitFindCall.Read(answer, Messages(3)).ShouldBeNull();

    [Test]
    public void The_guard_has_to_judge_every_message()
    {
        const string two = """{"messages":["none","none"],"sentence":"none","relation":"none","item":null}""";

        SecondQuestionCall.Question("A.", ["one", "two"], [new SecondQuestionEntry("active", "B.")])
            .ShouldBe("Sentence: A.\n\nMessages:\n1. one\n2. two\n\nStored entries:\ni01 (active): B.");
        SecondQuestionCall.Read(two, 2, 0).ShouldBe(SecondVerdict.Clear);
        SecondQuestionCall.Read(two, 3, 0).ShouldBe(SecondVerdict.Unclear);
        SecondQuestionCall.Read(two.Replace("[\"none\",", "[\"health\",", StringComparison.Ordinal), 2, 0).ShouldBe(SecondVerdict.Subject);
    }

    [TestCase("""{"kind":"Preference","keywords":[]}""", MemoryKind.Preference, 0)]
    [TestCase("""{"kind":"Preference","keywords":["Frei"]}""", MemoryKind.Preference, 0)]
    [TestCase("""{"kind":"Project","keywords":["Frei","discount"]}""", MemoryKind.Project, 2)]
    [TestCase("""{"kind":"Project","keywords":[]}""", null, 0)]
    [TestCase("""{"kind":null,"keywords":[]}""", null, 0)]
    [TestCase("""{"kind":"Rule","keywords":[]}""", null, 0)]
    [TestCase("""{"kind":"Preference"}""", null, 0)]
    [TestCase(null, null, 0)]
    public void An_unclear_kind_is_left_to_the_owner(string? answer, MemoryKind? kind, int keywords)
    {
        var read = HabitKindCall.Read(answer);

        read.Kind.ShouldBe(kind);
        read.Keywords.Count.ShouldBe(keywords);
    }

    [TestCase("""{"sentence":"Gewährt normalerweise 5 Prozent."}""", "Gewährt normalerweise 5 Prozent.")]
    [TestCase("""{"sentence":"Gewährt normalerweise\n5 Prozent."}""", "Gewährt normalerweise 5 Prozent.")]
    [TestCase("""{"sentence":"Gewährt normalerweise 10 Prozent."}""", null)]
    [TestCase("""{"sentence":"Gewährt normalerweise Prozente."}""", null)]
    [TestCase("""{"sentence":""}""", null)]
    [TestCase("""{"sentence":"5","note":"x"}""", null)]
    [TestCase(null, null)]
    public void A_sentence_with_other_numbers_is_not_shown(string? answer, string? sentence) =>
        HabitSentenceCall.Read(answer, Sentence).ShouldBe(sentence);

    [Test]
    public void A_sentence_that_is_too_long_is_not_shown() =>
        HabitSentenceCall.Read("{\"sentence\":\"" + new string('a', HabitLimits.SentenceMaxChars + 1) + "\"}", "A.").ShouldBeNull();

    [Test]
    public void Two_shared_messages_make_it_the_same_habit_whatever_the_words()
    {
        var messages = Messages(5);
        var stored = Stored(messages[0], messages[1], messages[2]);

        HabitMatch.Of([Habit("Other words.", messages[1], messages[2], messages[3])], [stored])
            .Refound.ShouldHaveSingleItem().Stored.ShouldBe(stored);
        var apart = HabitMatch.Of([Habit(Sentence, messages[2], messages[3], messages[4])], [stored]);
        apart.New.ShouldHaveSingleItem();
        apart.NotNamed.ShouldHaveSingleItem();
    }

    [Test]
    public void Of_two_habits_on_the_same_messages_each_finds_its_own_whatever_the_order()
    {
        var messages = Messages(3);
        var (first, second) = (Stored("A.", messages), Stored("B.", messages));

        var matches = HabitMatch.Of([Habit("B.", [.. messages]), Habit("A.", [.. messages])], [first, second]);

        matches.New.ShouldBeEmpty();
        matches.Refound.ShouldAllBe(pair => pair.Found.Sentence == pair.Stored.Habit.Sentence);
        matches.Refound.Count.ShouldBe(2);
    }

    [Test]
    public void The_same_sentence_wins_over_more_shared_messages_and_then_the_larger_share_wins()
    {
        var messages = Messages(4);
        var (more, same) = (Stored("A.", messages), Stored("B.", messages.Take(2)));

        HabitMatch.Of([Habit("B.", [.. messages])], [more, same]).Refound.ShouldHaveSingleItem().Stored.ShouldBe(same);
        HabitMatch.Of([Habit("C.", [.. messages])], [same, more]).Refound.ShouldHaveSingleItem().Stored.ShouldBe(more);
    }

    [Test]
    public void A_habit_with_many_new_messages_is_still_told_by_the_old_ones_it_named()
    {
        var messages = Messages(12);
        var stored = Stored(messages[0], messages[1], messages[2]);

        var found = Read(messages, Enumerable.Range(1, 12).Select(number => $"m{number:000}").ToArray()).Habits.ShouldHaveSingleItem();

        found.Messages.Count.ShouldBe(HabitLimits.EvidenceMax);
        found.Messages.ShouldNotContain(messages[0]);
        HabitMatch.Of([found], [stored]).Refound.ShouldHaveSingleItem();
    }

    [Test]
    public void Many_short_messages_stop_at_the_measured_number() =>
        HabitMessages.Fitting(Messages(HabitLimits.MessagesMax + 5)).Count.ShouldBe(HabitLimits.MessagesMax);

    [Test]
    public void After_a_reading_that_did_not_finish_half_of_both_amounts_is_sent()
    {
        HabitMessages.Fitting(Messages(HabitLimits.MessagesMax + 5), retry: true).Count.ShouldBe(HabitLimits.MessagesMax / 2);
        var longOnes = Messages(40).Select(message => message with { Text = new string('a', 1_000) }).ToList();
        HabitMessages.Fitting(longOnes).Count.ShouldBe(32);
        HabitMessages.Fitting(longOnes, retry: true).Count.ShouldBe(16);
    }

    private static FoundHabit Habit(string sentence, params ReadingMessage[] messages) =>
        new(sentence, messages, messages.Select(message => message.RunId).ToHashSet());

    private static FoundHabits Read(IReadOnlyList<ReadingMessage> messages, params string[] ids) =>
        HabitFindCall.Read(HabitBed.Found(Sentence, ids), messages).ShouldNotBeNull();

    private static HabitWithEvidence Stored(params ReadingMessage[] messages) => Stored(Sentence, messages);

    private static HabitWithEvidence Stored(string sentence, IEnumerable<ReadingMessage> messages)
    {
        var habit = new MemoryHabit { Id = Guid.NewGuid(), Sentence = sentence };
        return new HabitWithEvidence(
            habit,
            messages.Select(message => new MemoryHabitEvidence
            {
                HabitId = habit.Id, RunId = message.RunId, ConversationId = message.ConversationId,
            }).ToList());
    }

    private static List<ReadingMessage> Messages(int count) => Enumerable.Range(0, count).Select(day => Message(day, "text")).ToList();

    private static ReadingMessage Message(int day, string text) => new(Guid.NewGuid(), Guid.NewGuid(), Start.AddDays(day), text);
}
