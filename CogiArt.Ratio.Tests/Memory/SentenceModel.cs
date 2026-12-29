// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Llm.Providers;

namespace CogiArt.Ratio.Tests.Memory;

/// <summary>
/// The run's model as the search sentence sees it, without any provider: it keeps every request and the token it got and answers
/// with what the test set.
/// </summary>
internal sealed class SentenceModel : ILLMProvider
{
    internal const string Id = "sentence-model";
    internal const string Sentence = "Spitex pays by the hour.";

    public string ProviderId => "sentence";

    public string ProviderName => "Sentence";

    public bool IsEnabled => true;

    internal List<LLMProviderRequest> Requests { get; } = [];

    internal CancellationToken Token { get; private set; }

    internal Func<CancellationToken, Task<LLMProviderResponse>> Answer { get; set; } = _ => Task.FromResult(Says(Sentence));

    internal ConfiguredLlm Configured => new(this, Id);

    internal static LLMProviderResponse Says(string content) => new() { Content = content };

    public void Configure(LLMProvider providerConfig)
    {
    }

    public Task<LLMProviderResponse> ProcessAsync(LLMProviderRequest request, CancellationToken cancellationToken = default)
    {
        Requests.Add(request);
        Token = cancellationToken;
        return Answer(cancellationToken);
    }

    public Task<bool> ValidateApiKeyAsync(string apiKey) => Task.FromResult(true);
}
