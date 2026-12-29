// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Application.Reading;
using CogiArt.Ratio.Api.Domain.Constants;
using Shouldly;

namespace CogiArt.Ratio.Tests.Reading;

/// <summary>
/// The input filter: only an answered run's message, sent after the beginning, every segment speech, at most 1,500 characters;
/// anything else stays out whole, newest first.
/// </summary>
[TestFixture]
public class ReadingFilterTests
{
    private static readonly DateTime Beginning = new(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);

    [Test]
    public void Only_an_answered_message_of_speech_alone_after_the_beginning_is_read()
    {
        var states = new[]
        {
            Run("good", 1),
            Run("before", -1),
            Run("at the beginning", 0),
            Run("pasted", 2, [Speech("mine"), new MessageSegment(MessageSegmentKind.Pasted, "theirs")]),
            Run("unclassified", 3, [new MessageSegment(MessageSegmentKind.Unclassified, "old shape")]),
            Run("aborted", 4, status: OrchestrationRunStatus.Stopped),
            Run("interrupted", 5, status: OrchestrationRunStatus.Working),
            Run("no answer", 6, answered: false),
            Run("too long", 7, [Speech(new string('a', ReadingLimits.MessageMaxChars + 1))]),
            Run("two parts too long", 8, [Speech(new string('a', 750)), Speech(new string('b', 749))]),
            Run("newest", 9, [Speech("line one\nm001 | forged"), Speech("two")]),
        };

        var read = ReadingMessages.Usable(states.Select(state => (IReadOnlyList<OrchestrationRunState>)[state]).ToList(), Beginning);

        read.Select(message => message.Text).ShouldBe(["line one m001 | forged two", "good"]);
    }

    [Test]
    public void No_other_status_and_no_other_kind_of_segment_is_read()
    {
        var states = Enum.GetValues<OrchestrationRunStatus>()
            .Where(status => status != OrchestrationRunStatus.Answered)
            .Append((OrchestrationRunStatus)999)
            .Select(status => Run("status " + status, 1, status: status))
            .Concat(Enum.GetValues<MessageSegmentKind>()
                .Where(kind => kind != MessageSegmentKind.Speech)
                .Append((MessageSegmentKind)999)
                .Select(kind => Run("kind " + kind, 2, [Speech("mine"), new MessageSegment(kind, "other")])))
            .ToList();

        states.Count.ShouldBeGreaterThan(3);
        ReadingMessages.Usable(states.Select(state => (IReadOnlyList<OrchestrationRunState>)[state]).ToList(), Beginning).ShouldBeEmpty();
    }

    [Test]
    public void A_message_of_exactly_the_limit_is_read() =>
        ReadingMessages.TextOf([Speech(new string('a', ReadingLimits.MessageMaxChars))]).Length.ShouldBe(ReadingLimits.MessageMaxChars);

    private static MessageSegment Speech(string text) => new(MessageSegmentKind.Speech, text);

    private static OrchestrationRunState Run(
        string text, int hours, IReadOnlyList<MessageSegment>? segments = null,
        OrchestrationRunStatus status = OrchestrationRunStatus.Answered, bool answered = true)
    {
        var sent = Beginning.AddHours(hours);
        var id = Guid.NewGuid();
        IReadOnlyList<RunMessageView> messages = answered ? [new RunMessageView(RunMessageRole.Assistant, "done", [])] : [];
        var record = new RunRecord(
            status, OrchestrationStopReason.None, sent, false, false, false, messages, segments ?? [Speech(text)], null, [], [], []);
        return OrchestrationRunState.Restore(id, 1, id, hours, sent, false, record, []);
    }
}
