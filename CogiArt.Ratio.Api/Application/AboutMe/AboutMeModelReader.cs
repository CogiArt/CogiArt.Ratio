// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Llm.Providers;
using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Domain.Constants;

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
    /// <param name="cancellationToken">The request's end</param>
    public async Task<AboutMePrefill> ReadAsync(IReadOnlyList<RunMessageView> messages, CancellationToken cancellationToken)
    {
        var input = Input(messages);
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

    // Answers to the fixed questions first, then the newest: what does not fit is left out whole.
    private static string Input(IReadOnlyList<RunMessageView> messages)
    {
        var length = 0;
        var lines = messages
            .Select((message, index) => (Index: index, Asked: AboutMePrefillReader.AskedBefore(messages, index)?.Kind, Speech: AboutMePrefillReader.Speech(message)))
            .Where(line => !string.IsNullOrWhiteSpace(line.Speech))
            .Select(line => (line.Index, Answers: line.Asked is not null, Text: line.Asked is { } kind
                ? string.Format(AboutMeModelTexts.AnswerLine, kind, line.Speech)
                : string.Format(AboutMeModelTexts.FreeLine, line.Speech)))
            .OrderByDescending(line => line.Answers).ThenByDescending(line => line.Index)
            .TakeWhile(line => (length += line.Text.Length + 1) <= AboutMeModelLimits.MaxInputChars)
            .OrderBy(line => line.Index);
        return string.Join(LineBreak, lines.Select(line => line.Text));
    }
}
