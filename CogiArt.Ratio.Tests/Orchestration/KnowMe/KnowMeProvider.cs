// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Llm.Providers;

namespace CogiArt.Ratio.Tests.Orchestration.KnowMe;

/// <summary>
/// Stands before a provider: counts the calls and what they send and use, and refuses any call beyond the planned number.
/// </summary>
/// <param name="answer">Answers a request</param>
/// <param name="planned">The most calls that may be made</param>
internal sealed class KnowMeProvider(Func<LLMProviderRequest, CancellationToken, Task<LLMProviderResponse>> answer, int planned) : ILLMProvider
{
    internal const string BeyondPlan = "More calls than planned.";

    public string ProviderId => "know-me";

    public string ProviderName => "Know me";

    public bool IsEnabled => true;

    internal int Calls { get; private set; }

    internal int Failed { get; private set; }

    internal int SentChars { get; private set; }

    internal int OutputLimit { get; private set; }

    internal int InputTokens { get; private set; }

    internal int OutputTokens { get; private set; }

    public void Configure(LLMProvider providerConfig)
    {
    }

    public async Task<LLMProviderResponse> ProcessAsync(LLMProviderRequest request, CancellationToken cancellationToken = default)
    {
        if (Calls >= planned)
        {
            throw new InvalidOperationException(BeyondPlan);
        }

        Calls++;
        Failed++;
        SentChars += request.SystemPrompt.Length + request.Message.Length;
        OutputLimit += request.MaxTokens;
        var response = await answer(request, cancellationToken);
        Failed -= response.Success ? 1 : 0;
        InputTokens += response.Usage.TotalTokens - response.Usage.OutputTokens;
        OutputTokens += response.Usage.OutputTokens;
        return response;
    }

    public Task<bool> ValidateApiKeyAsync(string apiKey) => Task.FromResult(true);
}
