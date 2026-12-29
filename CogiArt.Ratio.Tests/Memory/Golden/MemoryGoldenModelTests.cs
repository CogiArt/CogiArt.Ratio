// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net.Http.Json;
using CogiArt.Common.Api.Llm.Providers;
using CogiArt.Common.Api.McpClient.Run;
using CogiArt.Ratio.Api.Application.Memory;
using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Api.Domain.Memory;
using CogiArt.Ratio.Tests.Api;
using CogiArt.Ratio.Tests.Integration;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Ratio.Tests.Memory.Golden;

/// <summary>
/// Opt-in measurement of the pass against a real model (the first test of Ratio against one). It runs only when
/// RATIO_GOLDEN_PROVIDER (a provider preset id), RATIO_GOLDEN_API_KEY and RATIO_GOLDEN_MODEL (the provider's model id) are set,
/// and a second time with RATIO_GOLDEN_WEAK_MODEL for a weaker model; otherwise it is ignored. Per language it reports how often the
/// kind and the command were read right and how often the stored text kept the keep-words and left out the source words; then how
/// often a rule applied in a run in another language. It never fails on quality: it is a measurement, not a gate.
/// </summary>
[TestFixture]
[NonParallelizable]
public class MemoryGoldenModelTests
{
    private const string MeasuredDay = "Monday, 1 March 2027 (2027-03-01), time zone Europe/Zurich";
    private const string ProviderVariable = "RATIO_GOLDEN_PROVIDER";
    private const string ApiKeyVariable = "RATIO_GOLDEN_API_KEY";
    private const string ModelVariable = "RATIO_GOLDEN_MODEL";
    private const string WeakModelVariable = "RATIO_GOLDEN_WEAK_MODEL";
    private const string GoldenModelId = "golden-model";
    private const string OwnerPassword = "golden-owner-password-5c1e";
    private const string SetupPath = "/api/session/setup";
    private const string ProvidersPath = "/api/llm/providers";
    private const string ModelsPath = "/api/llm/models";
    private const string TasksPath = "/api/llm/tasks";
    private const int CrossLanguageMaxTokens = 600;

    [TestCase(ModelVariable)]
    [TestCase(WeakModelVariable)]
    public async Task Measures_the_pass_and_the_cross_language_rule(string modelVariable)
    {
        var provider = Environment.GetEnvironmentVariable(ProviderVariable);
        var apiKey = Environment.GetEnvironmentVariable(ApiKeyVariable);
        var model = Environment.GetEnvironmentVariable(modelVariable);
        if (string.IsNullOrWhiteSpace(provider) || string.IsNullOrWhiteSpace(apiKey) || string.IsNullOrWhiteSpace(model))
        {
            Assert.Ignore($"Set {ProviderVariable}, {ApiKeyVariable} and {modelVariable} to measure the golden set against a real model.");
        }

        await TestDatabase.ResetAsync();
        await using var factory = new RatioApiFactory();
        var client = factory.CreateGuardedClient();
        await OkAsync(client.PostAsJsonAsync(SetupPath, new { password = OwnerPassword }));
        await OkAsync(client.PutAsJsonAsync($"{ProvidersPath}/{provider}", new { apiKey, isEnabled = true }));
        await OkAsync(client.PostAsJsonAsync(ModelsPath, new { modelId = GoldenModelId, modelName = model, apiModelId = model, providerId = provider }));
        await OkAsync(client.PutAsJsonAsync($"{ModelsPath}/{GoldenModelId}/enabled", new { isEnabled = true }));
        await OkAsync(client.PutAsJsonAsync($"{TasksPath}/{RatioLlmTaskKeys.MemoryPass}", new { modelId = GoldenModelId }));
        await OkAsync(client.PutAsJsonAsync($"{TasksPath}/{RatioLlmTaskKeys.Orchestration}", new { modelId = GoldenModelId }));

        var set = MemoryGoldenSetFile.Load();
        await using var scope = factory.Services.CreateAsyncScope();
        var pass = scope.ServiceProvider.GetRequiredService<MemoryPass>();
        var storedItems = new Dictionary<string, MemoryItem>(StringComparer.Ordinal);
        TestContext.Out.WriteLine($"Golden set, model {model}:");
        foreach (var language in set.Entries.GroupBy(entry => entry.Language))
        {
            int kinds = 0, commands = 0, texts = 0, textChecks = 0, anchoredChecks = 0, inSentence = 0, englishHits = 0, keywordCount = 0;
            foreach (var entry in language)
            {
                var input = MemoryPassInputBuilder.Build([[new MessageSegment(MessageSegmentKind.Speech, entry.Sentence)]], [], []);
                var entries = await pass.AskAsync(input, CancellationToken.None);
                kinds += KindHit(entry, entries) ? 1 : 0;
                commands += entries is not null && entries.Any(found => found.Command) == entry.ExpectedCommand ? 1 : 0;
                if (StoredText(entry, entries) is { } text)
                {
                    textChecks++;
                    texts += TextHit(entry, text) ? 1 : 0;
                }

                if (AnchoredEntry(entry, entries) is { } anchored)
                {
                    var cleaned = MemoryKeywords.Clean(anchored.Keywords);
                    var sentenceTokens = MemoryKeywordMatch.Tokens(entry.Sentence);
                    anchoredChecks++;
                    keywordCount += cleaned.Count;
                    inSentence += cleaned.Any(keyword => MemoryKeywordMatch.Matches(MemoryKeywordMatch.Tokens(keyword), sentenceTokens)) ? 1 : 0;
                    englishHits += entry.ExpectedEnglishKeywords.Any(expected =>
                        cleaned.Any(keyword => string.Equals(MemoryKeywordMatch.Key(keyword), MemoryKeywordMatch.Key(expected), StringComparison.Ordinal))) ? 1 : 0;
                    storedItems[entry.Id] = new MemoryItem
                    {
                        Id = Guid.NewGuid(),
                        Kind = anchored.Kind == MemoryPassKind.Project ? MemoryKind.Project : MemoryKind.Decision,
                        Text = anchored.Text,
                        Keywords = [.. cleaned],
                    };
                }
            }

            TestContext.Out.WriteLine(
                $"  {language.Key}: kind {kinds}/{language.Count()}, command {commands}/{language.Count()}, stored text {texts}/{textChecks}, "
                + $"keyword in sentence {inSentence}/{anchoredChecks}, expected English keyword {englishHits}/{anchoredChecks}, keywords {keywordCount}");
        }

        var retrieved = 0;
        foreach (var retrieval in set.Retrieval)
        {
            var selected = storedItems.TryGetValue(retrieval.EntryId, out var item)
                && MemorySelection.Select([item], [[new MessageSegment(MessageSegmentKind.Speech, retrieval.Question)]], MemoryLimits.SelectedMaxItems)
                    .Matches.Count > 0;
            retrieved += selected == retrieval.ExpectSelected ? 1 : 0;
            TestContext.Out.WriteLine($"  retrieval {retrieval.Id} ({retrieval.QuestionLanguage}): selected {selected}, expected {retrieval.ExpectSelected}");
        }

        TestContext.Out.WriteLine($"  retrieval as expected {retrieved}/{set.Retrieval.Count}");

        var llm = (await scope.ServiceProvider.GetRequiredService<ILlmProviderFactory>()
            .ResolveForTaskAsync(RatioLlmTaskKeys.Orchestration, CancellationToken.None)).ShouldNotBeNull();
        var applied = 0;
        foreach (var crossCase in set.CrossLanguage)
        {
            var response = await llm.Provider.ProcessAsync(new LLMProviderRequest
            {
                SystemPrompt = OrchestrationSystemPrompt.Build(new McpClientCatalog([], []), [], [crossCase.ItemText], string.Empty, today: MeasuredDay),
                Message = crossCase.RunMessage,
                ModelId = llm.ApiModelId,
                MaxTokens = CrossLanguageMaxTokens,
            });
            applied += response.Success && (response.Content ?? string.Empty).Contains(crossCase.MustContain, StringComparison.Ordinal) ? 1 : 0;
        }

        TestContext.Out.WriteLine($"  cross-language rule applied {applied}/{set.CrossLanguage.Count}");
    }

    private static bool KindHit(MemoryGoldenEntry entry, IReadOnlyList<MemoryPassEntry>? entries)
    {
        if (entries is null)
        {
            return false;
        }

        var kept = entries.Where(found => found.Kind != MemoryPassKind.OneOff).ToList();
        return entry.ExpectedKind is nameof(MemoryPassKind.OneOff) or MemoryGoldenSetFile.NoEntry
            ? kept.Count == 0
            : kept.Count > 0 && entry.AcceptedKinds.Contains(kept[0].Kind.ToString(), StringComparer.Ordinal);
    }

    private static MemoryPassEntry? AnchoredEntry(MemoryGoldenEntry entry, IReadOnlyList<MemoryPassEntry>? entries) =>
        entry.AcceptedKinds.Any(kind => kind is nameof(MemoryPassKind.Project) or nameof(MemoryPassKind.Decision))
            ? entries?.FirstOrDefault(found => found.Kind is MemoryPassKind.Project or MemoryPassKind.Decision)
            : null;

    private static string? StoredText(MemoryGoldenEntry entry, IReadOnlyList<MemoryPassEntry>? entries) =>
        entry.ExpectedKind is nameof(MemoryPassKind.Preference) or nameof(MemoryPassKind.Rule)
            ? entries?.FirstOrDefault(found => found.Kind != MemoryPassKind.OneOff && found.Text.Length > 0)?.Text
            : null;

    private static bool TextHit(MemoryGoldenEntry entry, string text) =>
        entry.KeepWords.All(word => text.Contains(word, StringComparison.Ordinal))
        && !entry.NotInText.Any(word => text.Contains(word, StringComparison.OrdinalIgnoreCase));

    private static async Task OkAsync(Task<HttpResponseMessage> call)
    {
        var response = await call;
        response.IsSuccessStatusCode.ShouldBeTrue(await response.Content.ReadAsStringAsync());
    }
}
