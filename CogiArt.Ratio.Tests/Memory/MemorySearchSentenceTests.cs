// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Llm.Providers;
using CogiArt.Ratio.Api.Application.Memory;
using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Api.Domain.Memory;
using Shouldly;

namespace CogiArt.Ratio.Tests.Memory;

/// <summary>
/// The call for a search sentence: when it is made at all, exactly what it sends, which answers are used, and that a model that
/// gives no sentence several times in a row is left alone for a while.
/// </summary>
[TestFixture]
public class MemorySearchSentenceTests
{
    private static readonly IReadOnlyList<MemoryItem> Enough = SentenceItems.Of(MemoryLimits.SendAllMaxItems + 1);
    private readonly ManualTimerClock _clock = new();
    private readonly SentenceModel _model = new();
    private readonly CapturingLogger<MemorySearchSentence> _logger = new();
    private MemorySearchSentence _sentences = null!;

    [SetUp]
    public void SetUp()
    {
        _model.Requests.Clear();
        _logger.Messages.Clear();
        _model.Answer = _ => Task.FromResult(SentenceModel.Says(SentenceModel.Sentence));
        _sentences = new MemorySearchSentence(new MemorySearchSentencePause(_clock), _clock, _logger);
    }

    [Test]
    public void The_message_holds_the_last_three_owner_messages_oldest_first()
    {
        var input = _sentences.Input(
            [Speech("zeroth"), Speech("first"), [Said("second"), Said("half")], Speech("newest")], Enough, _model.Configured);

        input.ShouldBe("Earlier messages:\n1. first\n2. second half\nNewest message:\nnewest");
    }

    [Test]
    public void Without_a_model_there_is_no_call() => _sentences.Input(FollowUp(), Enough, null).ShouldBeNull();

    [Test]
    public void With_as_many_items_as_are_all_sent_there_is_no_call()
    {
        _sentences.Input(FollowUp(), SentenceItems.Of(MemoryLimits.SendAllMaxItems), _model.Configured).ShouldBeNull();
        _sentences.Input(FollowUp(), Enough, _model.Configured).ShouldNotBeNull();
    }

    [Test]
    public void When_every_offerable_item_is_offered_anyway_there_is_no_call()
    {
        var offered = MemoryMeaningLimits.OfferMaxItems;

        _sentences.Input(FollowUp(), SentenceItems.Of(offered, rules: 20, pasted: 20), _model.Configured).ShouldBeNull();
        _sentences.Input(FollowUp(), SentenceItems.Of(offered + 1, rules: 20), _model.Configured).ShouldNotBeNull();
    }

    [TestCase(MessageSegmentKind.Pasted)]
    [TestCase(MessageSegmentKind.Unclassified)]
    public void A_newest_message_that_is_not_speech_in_every_part_means_no_call(MessageSegmentKind kind) =>
        _sentences.Input([Speech("before"), [Said("and this"), new MessageSegment(kind, "FOREIGN")]], Enough, _model.Configured).ShouldBeNull();

    [TestCase(MessageSegmentKind.Pasted)]
    [TestCase(MessageSegmentKind.Unclassified)]
    public void An_earlier_message_with_another_part_stays_out_whole(MessageSegmentKind kind)
    {
        var input = _sentences.Input(
            [Speech("clean"), [Said("mixed"), new MessageSegment(kind, "FOREIGN")], Speech("newest")], Enough, _model.Configured);

        input.ShouldBe("Earlier messages:\n1. clean\nNewest message:\nnewest");
    }

    [Test]
    public void Without_an_earlier_qualifying_message_in_the_window_there_is_no_call()
    {
        _sentences.Input([Speech("alone")], Enough, _model.Configured).ShouldBeNull();
        _sentences.Input([Speech("too old"), Pasted("x"), Pasted("y"), Speech("newest")], Enough, _model.Configured).ShouldBeNull();
        _sentences.Input([Speech("  "), Speech("newest")], Enough, _model.Configured).ShouldBeNull();
        _sentences.Input([Speech("before"), []], Enough, _model.Configured).ShouldBeNull();
        _sentences.Input([], Enough, _model.Configured).ShouldBeNull();
    }

    [Test]
    public void Each_message_is_cut_to_its_last_characters()
    {
        var input = _sentences.Input(
            [Speech("cut" + new string('a', MemoryMeaningLimits.QueryMaxChars)), Speech("newest")], Enough, _model.Configured)!;

        input.ShouldBe("Earlier messages:\n1. " + new string('a', MemoryMeaningLimits.QueryMaxChars) + "\nNewest message:\nnewest");
    }

    [Test]
    public async Task The_request_is_the_prompt_and_that_message_without_thinking_tools_or_history()
    {
        (await AskAsync("the input")).ShouldBe(SentenceModel.Sentence);

        var request = _model.Requests.ShouldHaveSingleItem();
        request.SystemPrompt.ShouldBe(MemoryTexts.SearchSentenceInstructions);
        request.Message.ShouldBe("the input");
        request.ModelId.ShouldBe(SentenceModel.Id);
        request.ThinkingBudgetTokens.ShouldBe(ThinkingBudgetConstants.Disabled);
        request.Temperature.ShouldBe(MemoryMeaningLimits.SentenceTemperature);
        request.MaxTokens.ShouldBe(MemoryMeaningLimits.SentenceMaxOutputTokens);
        request.AvailableFunctions.ShouldBeEmpty();
        request.ConversationHistory.ShouldBeEmpty();
        request.VolatileSystemPrompt.ShouldBeNull();
    }

    [TestCase("  A sentence.  \n", "A sentence.")]
    [TestCase("\r\n\r\nA sentence.\r\n\r\n", "A sentence.")]
    [TestCase("A\tsentence.\u0007", "A sentence.")]
    public async Task The_answer_is_trimmed_and_freed_of_control_characters(string content, string expected)
    {
        _model.Answer = _ => Task.FromResult(SentenceModel.Says(content));

        (await AskAsync()).ShouldBe(expected);
    }

    [TestCase("")]
    [TestCase("   \n ")]
    [TestCase("One.\nTwo.")]
    [TestCase("One.\rTwo.")]
    [TestCase("One.\u2028Two.")]
    public async Task An_unusable_answer_gives_no_sentence(string content)
    {
        _model.Answer = _ => Task.FromResult(SentenceModel.Says(content));

        (await AskAsync()).ShouldBeNull();
    }

    [Test]
    public async Task A_too_long_truncated_or_unsuccessful_answer_gives_no_sentence()
    {
        LLMProviderResponse[] answers =
        [
            SentenceModel.Says(new string('a', MemoryMeaningLimits.QueryMaxChars + 1)),
            new() { Content = "half", OutputTruncated = true },
            new() { Content = "refused", Success = false },
        ];
        foreach (var answer in answers)
        {
            _model.Answer = _ => Task.FromResult(answer);

            (await AskAsync()).ShouldBeNull();
        }
    }

    [Test]
    public async Task A_failing_model_gives_no_sentence()
    {
        _model.Answer = _ => throw new InvalidOperationException("secret words");

        (await AskAsync()).ShouldBeNull();
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task A_model_over_its_limit_is_really_cancelled_also_when_it_swallows_that(bool swallows)
    {
        _model.Answer = async token =>
        {
            _clock.Advance(MemoryMeaningLimits.SentenceTimeout);
            if (swallows)
            {
                return new LLMProviderResponse { Success = false };
            }

            await Task.Delay(Timeout.InfiniteTimeSpan, token);
            return SentenceModel.Says("never");
        };

        (await AskAsync()).ShouldBeNull();

        _model.Token.IsCancellationRequested.ShouldBeTrue();
        _logger.Messages.ShouldHaveSingleItem().Message.ShouldBe("Search sentence: 2000 ms, TimedOut.");
    }

    [Test]
    public async Task A_model_that_ignores_the_limit_does_not_hold_the_answer()
    {
        _model.Answer = token =>
        {
            var never = new TaskCompletionSource<LLMProviderResponse>();
            _ = Task.Run(() => _clock.Advance(MemoryMeaningLimits.SentenceTimeout));
            return never.Task;
        };

        (await AskAsync().WaitAsync(TimeSpan.FromSeconds(10))).ShouldBeNull();
    }

    [Test]
    public async Task The_cancelled_run_gets_through()
    {
        using var run = new CancellationTokenSource();
        _model.Answer = async token =>
        {
            await run.CancelAsync();
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
            return SentenceModel.Says("never");
        };

        await Should.ThrowAsync<OperationCanceledException>(() => _sentences.AskAsync(_model.Configured, "x", run.Token));
    }

    [Test]
    public async Task The_log_holds_duration_and_outcome_and_no_text()
    {
        _model.Answer = _ =>
        {
            _clock.Advance(TimeSpan.FromMilliseconds(700));
            return Task.FromResult(SentenceModel.Says(SentenceModel.Sentence));
        };

        await AskAsync("secret words");

        _logger.Messages.ShouldHaveSingleItem().Message.ShouldBe("Search sentence: 700 ms, Made.");
    }

    [TestCase("timeout")]
    [TestCase("failed")]
    [TestCase("thrown")]
    [TestCase("discarded")]
    [TestCase("truncated")]
    public async Task Three_calls_in_a_row_without_a_sentence_leave_the_model_alone_for_a_while(string kind)
    {
        for (var call = 0; call < MemoryMeaningLimits.SentenceMissesBeforePause; call++)
        {
            _sentences.Input(FollowUp(), Enough, _model.Configured).ShouldNotBeNull();
            await MissAsync(kind);
        }

        _sentences.Input(FollowUp(), Enough, _model.Configured).ShouldBeNull();
        _sentences.Input(FollowUp(), Enough, new ConfiguredLlm(_model, "another-model")).ShouldNotBeNull();
        _clock.Advance(MemoryMeaningLimits.SentencePause - TimeSpan.FromSeconds(1));
        _sentences.Input(FollowUp(), Enough, _model.Configured).ShouldBeNull();
        _clock.Advance(TimeSpan.FromSeconds(1));
        _sentences.Input(FollowUp(), Enough, _model.Configured).ShouldNotBeNull();
    }

    [Test]
    public async Task Misses_of_different_kinds_make_one_row()
    {
        await MissAsync("timeout");
        await MissAsync("failed");
        await MissAsync("discarded");

        _sentences.Input(FollowUp(), Enough, _model.Configured).ShouldBeNull();
    }

    [Test]
    public async Task A_made_sentence_ends_the_row()
    {
        await MissAsync("failed");
        await MissAsync("discarded");
        _model.Answer = _ => Task.FromResult(SentenceModel.Says(SentenceModel.Sentence));
        await AskAsync();
        await MissAsync("timeout");
        await MissAsync("discarded");

        _sentences.Input(FollowUp(), Enough, _model.Configured).ShouldNotBeNull();
    }

    [Test]
    public async Task A_cancelled_run_counts_as_nothing()
    {
        await MissAsync("failed");
        await MissAsync("failed");
        using var run = new CancellationTokenSource();
        _model.Answer = async token =>
        {
            await run.CancelAsync();
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
            return SentenceModel.Says("never");
        };
        await Should.ThrowAsync<OperationCanceledException>(() => _sentences.AskAsync(_model.Configured, "x", run.Token));

        _sentences.Input(FollowUp(), Enough, _model.Configured).ShouldNotBeNull();
        await MissAsync("failed");
        _sentences.Input(FollowUp(), Enough, _model.Configured).ShouldBeNull();
    }

    private async Task MissAsync(string kind)
    {
        _model.Answer = _ =>
        {
            switch (kind)
            {
                case "timeout":
                    _clock.Advance(MemoryMeaningLimits.SentenceTimeout);
                    return Task.FromResult(new LLMProviderResponse { Success = false });
                case "failed":
                    return Task.FromResult(new LLMProviderResponse { Success = false });
                case "thrown":
                    throw new HttpRequestException("down");
                case "truncated":
                    return Task.FromResult(new LLMProviderResponse { Content = "half", OutputTruncated = true });
                default:
                    return Task.FromResult(SentenceModel.Says("two\nlines"));
            }
        };
        await AskAsync();
    }

    private Task<string?> AskAsync(string input = "input") => _sentences.AskAsync(_model.Configured, input, CancellationToken.None);

    private static IReadOnlyList<IReadOnlyList<MessageSegment>> FollowUp() => [Speech("before"), Speech("newest")];

    private static MessageSegment Said(string text) => new(MessageSegmentKind.Speech, text);

    private static IReadOnlyList<MessageSegment> Speech(string text) => [Said(text)];

    private static IReadOnlyList<MessageSegment> Pasted(string text) => [new(MessageSegmentKind.Pasted, text)];
}
