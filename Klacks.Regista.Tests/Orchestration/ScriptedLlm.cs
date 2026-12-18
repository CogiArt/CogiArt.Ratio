// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Concurrent;
using System.Text.Json;
using Klacks.Common.Api.Llm.Providers;

namespace Klacks.Regista.Tests.Orchestration;

/// <summary>
/// A language model for the tests that never leaves the process: it answers each request with the next scripted step (or the text
/// <see cref="DefaultAnswer"/> when none is left) and keeps every request it got as one text (system prompt, history, message and
/// tool names), so a test can check what reached the model. It is also the provider factory, so no real provider can be resolved.
/// </summary>
internal sealed class ScriptedLlm : ILLMProvider, ILlmProviderFactory
{
    internal const string DefaultAnswer = "done";
    internal const string ModelId = "scripted-model";
    private const int StepInputTokens = 10;
    private const int StepOutputTokens = 5;

    public string ProviderId => "scripted";

    public string ProviderName => "Scripted";

    public bool IsEnabled => true;

    internal bool HasModel { get; set; } = true;

    internal ConcurrentQueue<Func<LLMProviderRequest, LLMProviderResponse>> Steps { get; } = new();

    internal List<LLMProviderRequest> Requests { get; } = [];

    internal string AllText => string.Join("\n", Requests.Select(Describe));

    internal static LLMProviderResponse Call(string name, object? arguments = null, int repeat = 1) => new()
    {
        FunctionCalls = Enumerable.Range(0, repeat).Select(_ => new LLMFunctionCall
        {
            FunctionName = name,
            Parameters = arguments is null
                ? []
                : JsonSerializer.Deserialize<Dictionary<string, object>>(JsonSerializer.Serialize(arguments))!,
        }).ToList(),
        Usage = new LLMUsage { InputTokens = StepInputTokens, OutputTokens = StepOutputTokens },
    };

    internal static LLMProviderResponse Text(string text) => new()
    {
        Content = text,
        Usage = new LLMUsage { InputTokens = StepInputTokens, OutputTokens = StepOutputTokens },
    };

    internal static string Describe(LLMProviderRequest request) =>
        request.SystemPrompt + "\n" + string.Join("\n", request.ConversationHistory.Select(message => message.Role + ": " + message.Content))
        + "\n" + request.Message + "\nTOOLS: " + string.Join(",", request.AvailableFunctions.Select(function => function.Name));

    public void Configure(LLMProvider providerConfig)
    {
    }

    public Task<LLMProviderResponse> ProcessAsync(LLMProviderRequest request, CancellationToken cancellationToken = default)
    {
        lock (Requests)
        {
            Requests.Add(request);
        }

        return Task.FromResult(Steps.TryDequeue(out var step) ? step(request) : Text(DefaultAnswer));
    }

    public Task<bool> ValidateApiKeyAsync(string apiKey) => Task.FromResult(true);

    public Task<ConfiguredLlm?> ResolveDefaultAsync(CancellationToken cancellationToken) => Resolve();

    public Task<ConfiguredLlm?> ResolveForTaskAsync(string taskKey, CancellationToken cancellationToken) => Resolve();

    private Task<ConfiguredLlm?> Resolve() => Task.FromResult(HasModel ? new ConfiguredLlm(this, ModelId) : null);
}
