// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AboutMe;
using CogiArt.Common.Api.Llm.Providers;
using CogiArt.Ratio.Api.Application.Memory;
using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Api.Domain.Memory;

namespace CogiArt.Ratio.Api.Application.AboutMe;

/// <summary>
/// One call of the model of the task <c>memory-pass</c> on the owner's own words of one conversation (scoped), for what the code
/// cannot read. It gets speech segments alone and the kind of the fixed question a message answers, never pasted text and never a
/// word of Ratio. No model, a failure, an unusable answer or more than <see cref="AboutMeModelLimits.Timeout"/> give nothing; only
/// the request's own cancellation gets through. The words and the answer are never stored or logged.
/// </summary>
/// <param name="llms">Resolves the model</param>
/// <param name="clock">The time source of the call's own limit</param>
/// <param name="logger">Duration and exception type only</param>
public sealed class AboutMeModelReader(ILlmProviderFactory llms, TimeProvider clock, ILogger<AboutMeModelReader> logger)
{
    private const char LineBreak = '\n';

    /// <param name="messages">The messages of the conversation, oldest first</param>
    /// <param name="facts">Sentences the memory pass assigned to a field: one about job or pastime marks its message as the answer to that
    /// question, also when the owner asked something back in between</param>
    /// <param name="cancellationToken">The request's end</param>
    public async Task<AboutMePrefill> ReadAsync(IReadOnlyList<RunMessageView> messages, IReadOnlyList<OwnerFactQuote> facts, CancellationToken cancellationToken)
    {
        var input = Input(messages, facts);
        if (input.Length == 0)
        {
            return AboutMePrefill.Empty;
        }

        using var limit = new CancellationTokenSource(AboutMeModelLimits.Timeout, clock);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, limit.Token);
        var began = clock.GetTimestamp();
        try
        {
            var prefill = await AskAsync(input, string.Join(LineBreak, messages.Select(AboutMePrefillReader.Speech)), linked.Token).WaitAsync(linked.Token);
            logger.LogInformation("About me: the model answered after {ElapsedMs} ms", (long)clock.GetElapsedTime(began).TotalMilliseconds);
            return prefill;
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(
                "About me: the model call failed after {ElapsedMs} ms ({ExceptionType})",
                (long)clock.GetElapsedTime(began).TotalMilliseconds, exception.GetType().Name);
            return AboutMePrefill.Empty;
        }
    }

    private async Task<AboutMePrefill> AskAsync(string input, string said, CancellationToken cancellationToken)
    {
        if (await llms.ResolveForTaskAsync(RatioLlmTaskKeys.MemoryPass, cancellationToken) is not { } llm)
        {
            return AboutMePrefill.Empty;
        }

        var response = await llm.Provider.ProcessAsync(
            new LLMProviderRequest
            {
                SystemPrompt = AboutMeModelTexts.Instructions,
                Message = input,
                ModelId = llm.ApiModelId,
                MaxTokens = AboutMeModelLimits.MaxOutputTokens,
                Temperature = AboutMeModelLimits.Temperature,
                ThinkingBudgetTokens = ThinkingBudgetConstants.Disabled,
            },
            cancellationToken);
        return response.Success && !response.OutputTruncated ? AboutMeModelAnswer.Read(response.Content, said) : AboutMePrefill.Empty;
    }

    // Answers to the fixed questions first, then the newest: a message that does not fit is left out whole, and only that one.
    private static string Input(IReadOnlyList<RunMessageView> messages, IReadOnlyList<OwnerFactQuote> facts)
    {
        var candidates = messages
            .Select((message, index) => (Index: index, Speech: AboutMePrefillReader.Speech(message)))
            .Select(line => (line.Index, Asked: AboutMePrefillReader.AskedBefore(messages, line.Index)?.Kind ?? Assigned(facts, line.Speech), line.Speech))
            .Where(line => !string.IsNullOrWhiteSpace(line.Speech))
            .OrderByDescending(line => line.Asked is not null).ThenByDescending(line => line.Index);
        var left = AboutMeModelLimits.MaxInputChars;
        var lines = new SortedList<int, string>();
        foreach (var (index, asked, speech) in candidates)
        {
            var line = asked is { } kind ? string.Format(AboutMeModelTexts.AnswerLine, kind, speech) : string.Format(AboutMeModelTexts.FreeLine, speech);
            if (line.Length < left)
            {
                lines.Add(index, line);
                left -= line.Length + 1;
            }
        }

        return string.Join(LineBreak, lines.Values);
    }

    private static AboutMeKind? Assigned(IReadOnlyList<OwnerFactQuote> facts, string speech)
    {
        var said = MemoryQuote.Normalize(speech);
        return facts.Where(fact => MemoryQuote.Occurs(fact.Quote, said, MemoryLimits.FactQuoteMinChars)).Select(fact => fact.Field switch
        {
            AboutOwnerField.Occupation => AboutMeKind.Occupation,
            AboutOwnerField.Hobby => AboutMeKind.Hobby,
            _ => (AboutMeKind?)null,
        }).FirstOrDefault(kind => kind is not null);
    }
}
