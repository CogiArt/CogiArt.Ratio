// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Concurrent;
using System.Text.Json;
using CogiArt.Common.Api.Llm.Providers;
using CogiArt.Ratio.Api.Application.AboutMe;
using CogiArt.Ratio.Api.Application.Habits;
using CogiArt.Ratio.Api.Application.Memory;
using CogiArt.Ratio.Api.Application.Promises;
using CogiArt.Ratio.Api.Application.Reading;
using CogiArt.Ratio.Api.Domain.Constants;

namespace CogiArt.Ratio.Tests.Orchestration;

/// <summary>
/// A language model for the tests that never leaves the process: it answers each request with the next scripted step (or the text
/// <see cref="DefaultAnswer"/> when none is left) and keeps every request it got as one text (system prompt, history, message and
/// tool names), so a test can check what reached the model. It is also the provider factory, so no real provider can be resolved.
/// A test can give it a second scripted model for the task <c>memory-pass</c> (<see cref="PassModel"/>); without one every task gets this model.
/// </summary>
internal sealed class ScriptedLlm : ILLMProvider, ILlmProviderFactory
{
    internal const string DefaultAnswer = "done";
    internal const string EmptyPassAnswer = "{\"entries\":[]}";
    internal const string ModelId = "scripted-model";
    private const int StepInputTokens = 10;
    private const int StepOutputTokens = 5;

    public string ProviderId => "scripted";

    public string ProviderName => "Scripted";

    public bool IsEnabled => true;

    internal bool HasModel { get; set; } = true;

    /// <summary>The display name the resolution gives with the model, or null.</summary>
    internal string? ResolvedName { get; set; }

    internal string ResolvedModelId { get; set; } = ModelId;

    /// <summary>Runs at every resolution, so a test can act between two steps of a caller.</summary>
    internal Action? OnResolve { get; set; }

    /// <summary>The answer when no scripted step is left.</summary>
    internal string DefaultText { get; init; } = DefaultAnswer;

    /// <summary>The model of the memory pass, or null to answer that task with this model too.</summary>
    internal ScriptedLlm? PassModel { get; init; }

    /// <summary>Called when the model of a run is resolved, which the run does before it builds its system prompt.</summary>
    internal Action? ResolvingRunModel { get; set; }

    internal ConcurrentQueue<Func<LLMProviderRequest, LLMProviderResponse>> Steps { get; } = new();

    /// <summary>The answers to the calls of the weekly reading; null names no matter. Such a call takes no step.</summary>
    internal Func<LLMProviderRequest, CancellationToken, Task<LLMProviderResponse>>? ReadingStep { get; set; }

    internal List<LLMProviderRequest> ReadingRequests { get; } = [];

    /// <summary>The answers to the calls of the promises; by default nothing is found and every line is free. Such a call takes no step.</summary>
    internal Func<LLMProviderRequest, CancellationToken, Task<LLMProviderResponse>>? PromiseStep { get; set; }

    internal List<LLMProviderRequest> PromiseRequests { get; } = [];

    /// <summary>The answers to the calls of the reading for habits; by default nothing is found. Such a call takes no step.</summary>
    internal Func<LLMProviderRequest, CancellationToken, Task<LLMProviderResponse>>? HabitStep { get; set; }

    internal List<LLMProviderRequest> HabitRequests { get; } = [];

    /// <summary>The answer to the call for a search sentence; null answers it without success. Such a call takes no step.</summary>
    internal Func<LLMProviderRequest, LLMProviderResponse>? SentenceStep { get; set; }

    internal List<LLMProviderRequest> SentenceRequests { get; } = [];

    /// <summary>The answer to the call that reads the pre-fill for «About me»; null answers it without success. Such a call takes no step.</summary>
    internal Func<LLMProviderRequest, LLMProviderResponse>? PrefillStep { get; set; }

    internal List<LLMProviderRequest> PrefillRequests { get; } = [];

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
        if (request.SystemPrompt == MemoryTexts.SearchSentenceInstructions)
        {
            lock (SentenceRequests)
            {
                SentenceRequests.Add(request);
            }

            return Task.FromResult(SentenceStep?.Invoke(request) ?? new LLMProviderResponse { Success = false });
        }

        if (request.SystemPrompt is ReadingInstructions.LongTurns or ReadingInstructions.SecondQuestion)
        {
            lock (ReadingRequests)
            {
                ReadingRequests.Add(request);
            }

            return ReadingStep?.Invoke(request, cancellationToken) ?? Task.FromResult(Text("{\"matters\":[]}"));
        }

        if (request.SystemPrompt is PromiseInstructions.Find or PromiseInstructions.Guard)
        {
            lock (PromiseRequests)
            {
                PromiseRequests.Add(request);
            }

            return PromiseStep?.Invoke(request, cancellationToken)
                ?? Task.FromResult(Text(request.SystemPrompt == PromiseInstructions.Find ? "{\"promises\":[]}" : "{\"subjects\":[]}"));
        }

        if (request.SystemPrompt is HabitInstructions.Find or HabitInstructions.Guard or HabitInstructions.Kind or HabitInstructions.Translate)
        {
            lock (HabitRequests)
            {
                HabitRequests.Add(request);
            }

            return HabitStep?.Invoke(request, cancellationToken) ?? Task.FromResult(Text("{\"habits\":[]}"));
        }

        if (request.SystemPrompt == AboutMeModelTexts.Instructions)
        {
            lock (PrefillRequests)
            {
                PrefillRequests.Add(request);
            }

            return Task.FromResult(PrefillStep?.Invoke(request) ?? new LLMProviderResponse { Success = false });
        }

        lock (Requests)
        {
            Requests.Add(request);
        }

        return Task.FromResult(Steps.TryDequeue(out var step) ? step(request) : Text(DefaultText));
    }

    public Task<bool> ValidateApiKeyAsync(string apiKey) => Task.FromResult(true);

    public Task<ConfiguredLlm?> ResolveDefaultAsync(CancellationToken cancellationToken) => Resolve();

    public Task<ConfiguredLlm?> ResolveForTaskAsync(string taskKey, CancellationToken cancellationToken)
    {
        if (string.Equals(taskKey, RatioLlmTaskKeys.Orchestration, StringComparison.Ordinal))
        {
            ResolvingRunModel?.Invoke();
        }

        return PassModel is not null && string.Equals(taskKey, RatioLlmTaskKeys.MemoryPass, StringComparison.Ordinal)
            ? PassModel.Resolve()
            : Resolve();
    }

    internal Task<ConfiguredLlm?> Resolve()
    {
        OnResolve?.Invoke();
        return Task.FromResult(HasModel ? new ConfiguredLlm(this, ResolvedModelId, ProviderName: ResolvedName) : null);
    }
}
