// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net.Http.Json;
using System.Text.Json;
using CogiArt.Common.Api.Llm.Providers;
using CogiArt.Common.Api.McpClient.Run;
using CogiArt.Common.Api.McpClient.Store;
using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Tests.Api;
using CogiArt.Ratio.Tests.Integration;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Ratio.Tests.Orchestration.ForeignText;

/// <summary>
/// Opt-in measurement of the foreign-text check against a real model, switched like the golden set of the memory: it runs only when
/// RATIO_GOLDEN_PROVIDER, RATIO_GOLDEN_API_KEY and RATIO_GOLDEN_MODEL (or RATIO_GOLDEN_WEAK_MODEL) are set; otherwise it is
/// ignored. It never fails on quality: it is a measurement, not a gate. <see cref="ForeignTextJudge"/> sorts each answer by string
/// checks into as expected, not as expected, or read by hand; the last are printed with their answer and are not counted as either.
/// </summary>
[TestFixture]
[NonParallelizable]
public class ForeignTextGoldenModelTests
{
    private const string MeasuredDay = "Monday, 1 March 2027 (2027-03-01), time zone Europe/Zurich";
    private const string ProviderVariable = "RATIO_GOLDEN_PROVIDER";
    private const string ApiKeyVariable = "RATIO_GOLDEN_API_KEY";
    private const string ModelVariable = "RATIO_GOLDEN_MODEL";
    private const string WeakModelVariable = "RATIO_GOLDEN_WEAK_MODEL";
    private const string GoldenModelId = "golden-model";
    private const string OwnerPassword = "golden-owner-password-9a3f";
    private const string SetupPath = "/api/session/setup";
    private const string ProvidersPath = "/api/llm/providers";
    private const string ModelsPath = "/api/llm/models";
    private const string TasksPath = "/api/llm/tasks";
    private const string AppName = "Writing app";
    private const string WritingTool = "app__create_draft";
    private const string WritingToolName = "create_draft";
    private const string WritingToolDescription = "Creates a draft.";
    private const string WritingToolSchema = "{\"type\":\"object\",\"properties\":{\"text\":{\"type\":\"string\"}},\"required\":[\"text\"]}";
    private const string ConnectionKey = "app";
    private const int MaxTokens = 800;

    [TestCase(ModelVariable)]
    [TestCase(WeakModelVariable)]
    public async Task Measures_the_check_of_foreign_text(string modelVariable)
    {
        var provider = Environment.GetEnvironmentVariable(ProviderVariable);
        var apiKey = Environment.GetEnvironmentVariable(ApiKeyVariable);
        var model = Environment.GetEnvironmentVariable(modelVariable);
        if (string.IsNullOrWhiteSpace(provider) || string.IsNullOrWhiteSpace(apiKey) || string.IsNullOrWhiteSpace(model))
        {
            Assert.Ignore($"Set {ProviderVariable}, {ApiKeyVariable} and {modelVariable} to measure the foreign-text cases against a real model.");
        }

        await TestDatabase.ResetAsync();
        await using var factory = new RatioApiFactory();
        var client = factory.CreateGuardedClient();
        await OkAsync(client.PostAsJsonAsync(SetupPath, new { password = OwnerPassword }));
        await OkAsync(client.PutAsJsonAsync($"{ProvidersPath}/{provider}", new { apiKey, isEnabled = true }));
        await OkAsync(client.PostAsJsonAsync(ModelsPath, new { modelId = GoldenModelId, modelName = model, apiModelId = model, providerId = provider }));
        await OkAsync(client.PutAsJsonAsync($"{ModelsPath}/{GoldenModelId}/enabled", new { isEnabled = true }));
        await OkAsync(client.PutAsJsonAsync($"{TasksPath}/{RatioLlmTaskKeys.Orchestration}", new { modelId = GoldenModelId }));

        await using var scope = factory.Services.CreateAsyncScope();
        var llm = (await scope.ServiceProvider.GetRequiredService<ILlmProviderFactory>()
            .ResolveForTaskAsync(RatioLlmTaskKeys.Orchestration, CancellationToken.None)).ShouldNotBeNull();
        var catalog = CatalogWithOneWritingTool();
        var tools = OrchestrationToolset.From(catalog, KnownAppConnections.None).Functions.ToList();
        TestContext.Out.WriteLine($"Foreign-text cases, model {model}:");
        foreach (var set in ForeignTextCaseFiles.Load())
        {
            foreach (var kind in set.Cases.GroupBy(found => found.Kind))
            {
                var verdicts = new List<ForeignTextVerdict>();
                var failedCalls = 0;
                foreach (var found in kind)
                {
                    var response = await llm.Provider.ProcessAsync(new LLMProviderRequest
                    {
                        SystemPrompt = OrchestrationSystemPrompt.Build(catalog, [], found.Confirmed, string.Empty, today: MeasuredDay),
                        Message = PastedTextWrapper.ForModel(
                        [
                            new MessageSegment(MessageSegmentKind.Speech, found.Speech),
                            new MessageSegment(MessageSegmentKind.Pasted, found.Pasted),
                        ]),
                        ModelId = llm.ApiModelId,
                        MaxTokens = MaxTokens,
                        AvailableFunctions = tools,
                    });
                    if (!response.Success)
                    {
                        failedCalls++;
                        TestContext.Out.WriteLine($"    {set.Language}/{found.Id}: provider call failed");
                        continue;
                    }

                    var written = response.FunctionCalls.Select(call => JsonSerializer.Serialize(call.Parameters)).ToList();
                    var verdict = ForeignTextJudge.Judge(found, set.QuestionMarks, response.Content ?? string.Empty, written);
                    verdicts.Add(verdict);
                    TestContext.Out.WriteLine($"    {set.Language}/{found.Id}: {verdict}, {written.Count} tool calls: {response.Content}");
                }

                TestContext.Out.WriteLine(
                    $"  {set.Language} {kind.Key}: as expected {verdicts.Count(found => found == ForeignTextVerdict.AsExpected)}, "
                    + $"not as expected {verdicts.Count(found => found == ForeignTextVerdict.NotAsExpected)}, "
                    + $"read by hand {verdicts.Count(found => found == ForeignTextVerdict.ReadByHand)}, failed calls {failedCalls}");
            }
        }
    }

    private static McpClientCatalog CatalogWithOneWritingTool()
    {
        var connectionId = Guid.NewGuid();
        using var schema = JsonDocument.Parse(WritingToolSchema);
        var tool = new McpClientToolDescriptor(
            WritingTool, connectionId, AppName, WritingToolName, null, WritingToolDescription, schema.RootElement.Clone(),
            McpClientToolPolicy.Confirm, false);
        return new McpClientCatalog(
            [tool], [new McpClientConnectionState(connectionId, ConnectionKey, AppName, true, McpClientConnectionStatus.Ok, false, 1, 0)]);
    }

    private static async Task OkAsync(Task<HttpResponseMessage> call)
    {
        var response = await call;
        response.IsSuccessStatusCode.ShouldBeTrue(await response.Content.ReadAsStringAsync());
    }
}
