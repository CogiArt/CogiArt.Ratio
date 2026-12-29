// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Llm.Providers;
using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Api.Domain.Memory;

namespace CogiArt.Ratio.Api.Application.Memory;

/// <summary>
/// For a follow-up, the run's own model turns the owner's last messages into one search sentence (scoped). Only messages that are
/// speech in every part go to it. A call that fails, is too slow or answers something unusable gives no sentence and never holds the
/// answer up; only the run's own cancellation gets through. The sentence and the messages are never stored or logged.
/// </summary>
/// <param name="pause">The models that are left alone because they gave no sentence several times in a row</param>
/// <param name="clock">The time source of the call's own limit</param>
/// <param name="logger">Duration and kind of outcome only</param>
public sealed class MemorySearchSentence(MemorySearchSentencePause pause, TimeProvider clock, ILogger<MemorySearchSentence> logger)
{
    private const char Space = ' ';
    private const string LineBreak = "\n";

    /// <summary>The user message of the call, or null when no call is to be made.</summary>
    /// <param name="ownerMessages">The segments of the owner's messages of the conversation, oldest first; the last is the newest</param>
    /// <param name="activeItems">The owner's active items</param>
    /// <param name="model">The run's model, or null without one</param>
    public string? Input(
        IReadOnlyList<IReadOnlyList<MessageSegment>> ownerMessages, IReadOnlyList<MemoryItem> activeItems, ConfiguredLlm? model)
    {
        if (model is null || activeItems.Count <= MemoryLimits.SendAllMaxItems
            || activeItems.Count(item => MemoryKinds.IsAnchored(item.Kind) && !MemoryOrigins.IsPasted(item.Origin))
                <= MemoryMeaningLimits.OfferMaxItems
            || pause.Holds(model.ApiModelId))
        {
            return null;
        }

        var window = ownerMessages.TakeLast(MemoryMeaningLimits.SentenceMessages).Select(Qualified).ToList();
        if (window.Count == 0 || window[^1].Length == 0)
        {
            return null;
        }

        var earlier = window.SkipLast(1).Where(message => message.Length > 0).ToList();
        if (earlier.Count == 0)
        {
            return null;
        }

        var lines = earlier.Select((message, index) => string.Format(MemoryTexts.SearchSentenceLine, index + 1, message));
        return string.Join(LineBreak,
            [MemoryTexts.SearchSentenceEarlierHeading, .. lines, MemoryTexts.SearchSentenceNewestHeading, window[^1]]);
    }

    /// <summary>The one call, under its own time limit; the sentence, or null when there is none to use.</summary>
    /// <param name="model">The run's model</param>
    /// <param name="input">The user message from <see cref="Input"/></param>
    /// <param name="cancellationToken">The run's cancellation</param>
    public async Task<string?> AskAsync(ConfiguredLlm model, string input, CancellationToken cancellationToken)
    {
        using var limit = new CancellationTokenSource(MemoryMeaningLimits.SentenceTimeout, clock);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, limit.Token);
        var began = clock.GetTimestamp();
        LLMProviderResponse? response = null;
        try
        {
            var request = new LLMProviderRequest
            {
                SystemPrompt = MemoryTexts.SearchSentenceInstructions,
                Message = input,
                ModelId = model.ApiModelId,
                MaxTokens = MemoryMeaningLimits.SentenceMaxOutputTokens,
                Temperature = MemoryMeaningLimits.SentenceTemperature,
                ThinkingBudgetTokens = ThinkingBudgetConstants.Disabled,
            };
            response = await model.Provider.ProcessAsync(request, linked.Token).WaitAsync(linked.Token);
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
        }

        cancellationToken.ThrowIfCancellationRequested();
        var (outcome, sentence) = Judge(response, limit.IsCancellationRequested);
        if (outcome == MemorySearchSentenceOutcome.Made)
        {
            pause.Made(model.ApiModelId);
        }
        else
        {
            pause.Missed(model.ApiModelId);
        }

        logger.LogInformation("Search sentence: {ElapsedMs} ms, {Outcome}.", (long)clock.GetElapsedTime(began).TotalMilliseconds, outcome);
        return sentence;
    }

    private static (MemorySearchSentenceOutcome Outcome, string? Sentence) Judge(LLMProviderResponse? response, bool overLimit)
    {
        if (overLimit)
        {
            return (MemorySearchSentenceOutcome.TimedOut, null);
        }

        if (response?.Success != true)
        {
            return (MemorySearchSentenceOutcome.Failed, null);
        }

        var lines = (response.Content ?? string.Empty).ReplaceLineEndings(LineBreak)
            .Split(LineBreak, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (response.OutputTruncated || lines.Length != 1)
        {
            return (MemorySearchSentenceOutcome.Discarded, null);
        }

        var sentence = string.Concat(lines[0].Select(character => char.IsControl(character) ? Space : character)).Trim();
        return sentence.Length == 0 || sentence.Length > MemoryMeaningLimits.QueryMaxChars
            ? (MemorySearchSentenceOutcome.Discarded, null)
            : (MemorySearchSentenceOutcome.Made, sentence);
    }

    private static string Qualified(IReadOnlyList<MessageSegment> message) =>
        message.All(segment => segment.Kind == MessageSegmentKind.Speech) ? MemoryMeaningQuery.SpeechOf(message) : string.Empty;
}
