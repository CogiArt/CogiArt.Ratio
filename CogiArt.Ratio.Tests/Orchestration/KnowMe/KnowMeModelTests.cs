// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Llm.Providers;
using CogiArt.Common.Api.Llm.Settings;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace CogiArt.Ratio.Tests.Orchestration.KnowMe;

/// <summary>
/// Opt-in measurement of the instructions for «About me» and the memory pass against a real model, which costs money. It runs only with
/// RATIO_KNOW_ME_RUN=yes beside RATIO_GOLDEN_PROVIDER, RATIO_GOLDEN_API_KEY and RATIO_GOLDEN_MODEL (<c>scripts/check-know-me.ps1 -Run</c>);
/// otherwise it is ignored and nothing is called. The key stays in memory; no error text of a provider is printed, since it may repeat
/// what was sent. It never fails on quality: it is a measurement, not a gate.
/// </summary>
[TestFixture]
[NonParallelizable]
public class KnowMeModelTests
{
    private const string RunVariable = "RATIO_KNOW_ME_RUN";
    private const string RunValue = "yes";
    private const string ProviderVariable = "RATIO_GOLDEN_PROVIDER";
    private const string ApiKeyVariable = "RATIO_GOLDEN_API_KEY";
    private const string ModelVariable = "RATIO_GOLDEN_MODEL";
    private const string HeldInMemory = "held in memory";
    private static readonly TimeSpan CallLimit = TimeSpan.FromMinutes(2);

    [Test]
    public async Task Measures_the_two_instructions()
    {
        var model = Environment.GetEnvironmentVariable(ModelVariable);
        var providerId = Environment.GetEnvironmentVariable(ProviderVariable);
        if (Environment.GetEnvironmentVariable(RunVariable) != RunValue || string.IsNullOrWhiteSpace(model) || string.IsNullOrWhiteSpace(providerId)
            || string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(ApiKeyVariable)))
        {
            Assert.Ignore($"Set {RunVariable}={RunValue}, {ProviderVariable}, {ApiKeyVariable} and {ModelVariable} to ask a real model.");
        }

        using var http = new HttpClient { Timeout = CallLimit };
        var real = await ProviderAsync(providerId, http);
        if (real is null)
        {
            Assert.Fail("The provider could not be set up: check its id and the form of the key.");
        }

        var cases = KnowMeCaseFile.Load();
        var provider = new KnowMeProvider(real!.ProcessAsync, cases.Sum(KnowMeRun.Calls));
        var all = new List<KnowMeFinding>();
        TestContext.Out.WriteLine($"KNOW-ME model {model}");
        foreach (var asked in cases)
        {
            var failedBefore = provider.Failed;
            var findings = await KnowMeRun.RunAsync(asked, provider, model!);
            all.AddRange(findings);
            var off = findings.Where(finding => finding.Outcome != KnowMeOutcome.Right).OrderByDescending(finding => finding.Outcome).ToList();
            var failed = provider.Failed > failedBefore ? ", a call failed" : string.Empty;
            TestContext.Out.WriteLine($"KNOW-ME {asked.Id}: {(off.Count == 0 ? "right" : "not right")}{failed}");
            foreach (var finding in off)
            {
                var known = finding.Source == KnowMeRun.Card && asked.CardLimit?.Contains(finding.Field) == true ? " (known limit of the card)" : string.Empty;
                TestContext.Out.WriteLine(
                    $"KNOW-ME    {finding.Source} {finding.Outcome} {finding.Field}: found {finding.Found ?? "nothing"}, expected {finding.Expected ?? "nothing"}{known}");
            }
        }

        foreach (var source in all.GroupBy(finding => finding.Source))
        {
            TestContext.Out.WriteLine(
                $"KNOW-ME total {source.Key}: right {source.Count(finding => finding.Outcome == KnowMeOutcome.Right)}, "
                + $"missing {source.Count(finding => finding.Outcome == KnowMeOutcome.Missing)}, "
                + $"wrong {source.Count(finding => finding.Outcome == KnowMeOutcome.Wrong)}, "
                + $"penalty {KnowMeJudge.Penalty(source.ToList())} (missing 1, wrong {KnowMeJudge.WrongWeight})");
        }

        TestContext.Out.WriteLine(
            $"KNOW-ME calls {provider.Calls}, failed {provider.Failed}, tokens in {provider.InputTokens}, tokens out {provider.OutputTokens}");
    }

    // An exception here may carry the key (a header of a wrong form), so only its absence of a result is told.
    private static async Task<ILLMProvider?> ProviderAsync(string providerId, HttpClient http)
    {
        var preset = LlmProviderPresets.All.FirstOrDefault(found => string.Equals(found.ProviderId, providerId, StringComparison.OrdinalIgnoreCase));
        if (preset is null)
        {
            return null;
        }

        try
        {
            var services = new ServiceCollection().AddLogging().AddSingleton(Options.Create(new CogiArtCommonOptions())).BuildServiceProvider();
            var usability = new LlmModelUsability(null!, new EnvironmentKey(ApiKeyVariable), new UnreadableKeyLog(), NullLogger<LlmModelUsability>.Instance);
            var factory = new LlmProviderFactory(
                services, null!, null!, null!, null!, usability, NullLogger<LlmProviderFactory>.Instance, new NoLlmProviderRest());
            return await factory.CreateProviderAsync(
                new LlmProviderSetting
                {
                    ProviderId = preset.ProviderId, ProviderName = preset.ProviderName, BaseUrl = preset.BaseUrl, ApiVersion = preset.ApiVersion,
                    RequiresApiKey = preset.RequiresApiKey, ProtectedApiKey = HeldInMemory, IsEnabled = true,
                },
                http, CancellationToken.None);
        }
        catch (Exception exception)
        {
            TestContext.Out.WriteLine($"KNOW-ME the provider could not be set up ({exception.GetType().Name})");
            return null;
        }
    }
}
