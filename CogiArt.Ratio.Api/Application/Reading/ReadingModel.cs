// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Llm.Providers;
using CogiArt.Ratio.Api.Domain.Constants;

namespace CogiArt.Ratio.Api.Application.Reading;

/// <summary>
/// The model calls of the weekly reading and of the promises: the model of the memory pass, the fixed instruction and one question, no tools and no history. A
/// failed, late or cut answer gives no content; it is never repaired. The provider's error text is never read.
/// </summary>
/// <param name="scopes">Creates the scope in which the model of the memory pass is resolved</param>
/// <param name="clock">The time source of the time limits</param>
/// <param name="logger">Exception types only</param>
public sealed class ReadingModel(IServiceScopeFactory scopes, TimeProvider clock, ILogger<ReadingModel> logger)
{
    /// <returns>The configured model of the memory pass, or null when there is none</returns>
    public async Task<ConfiguredLlm?> ResolveAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ILlmProviderFactory>().ResolveForTaskAsync(RatioLlmTaskKeys.MemoryPass, cancellationToken);
    }

    /// <param name="llm">The resolved model</param>
    /// <param name="instructions">The fixed instruction</param>
    /// <param name="question">The one message</param>
    /// <param name="maxTokens">The output cap</param>
    /// <param name="timeoutSeconds">The time limit</param>
    /// <param name="cancellationToken">Ends the call (switched off, deleted, shutdown); it then throws</param>
    public async Task<ReadingCallAnswer> AskAsync(
        ConfiguredLlm llm, string instructions, string question, int maxTokens, int timeoutSeconds, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(timeoutSeconds), clock);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, limit.Token);
        try
        {
            var response = await llm.Provider.ProcessAsync(
                new LLMProviderRequest { SystemPrompt = instructions, Message = question, ModelId = llm.ApiModelId, MaxTokens = maxTokens },
                linked.Token).WaitAsync(linked.Token);
            var usable = response.Success && !response.OutputTruncated;
            return new ReadingCallAnswer(usable ? response.Content : null, response.Usage.InputTokens, response.Usage.OutputTokens);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("Model call over stored messages failed ({ExceptionType})", exception.GetType().Name);
            return new ReadingCallAnswer(null, 0, 0);
        }
    }
}
