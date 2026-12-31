// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using CogiArt.Common.Api.Llm.Providers;
using CogiArt.Ratio.Api.Application.AboutMe;
using CogiArt.Ratio.Api.Application.Memory;
using CogiArt.Ratio.Api.Domain.Memory;
using Shouldly;

namespace CogiArt.Ratio.Tests.Orchestration.KnowMe;

/// <summary>
/// The check of the two instructions without any model: the conversations are sound, the comparison is right, and the plan of a real run
/// (number of calls, amount of text) is printed. Nothing here reaches a provider.
/// </summary>
[TestFixture]
public class KnowMeCaseTests
{
    private const int CharsPerToken = 4;
    private const int EmptyCases = 5;
    private const string Digits = "postalCode";
    private static readonly string[] Choices = ["addressForm", "gender", Digits];

    public static IEnumerable<string> Ids() => KnowMeCaseFile.Load().Select(asked => asked.Id);

    [Test]
    public void The_conversations_are_sound()
    {
        var cases = KnowMeCaseFile.Load();
        var fields = KnowMeJudge.Fields(AboutMePrefill.Empty).Keys.ToList();

        cases.Select(asked => asked.Id).ShouldBeUnique();
        cases.Count(asked => asked.Expected.Count == 0 && asked.Open is null).ShouldBe(EmptyCases);
        foreach (var asked in cases)
        {
            asked.Talk.ShouldAllBe(turn => turn.Ratio == null ^ turn.Person == null, asked.Id);
            asked.Talk.ShouldAllBe(turn => turn.Memory == null || turn.Person != null, asked.Id);
            asked.Expected.Keys.Concat(asked.Open ?? []).Concat(asked.CardLimit ?? []).ShouldBeSubsetOf(fields, asked.Id);
            asked.Talk.SelectMany(turn => turn.Memory ?? []).ShouldAllBe(
                fact => fact.Says.Length > 0 && (fact.Field == null || Enum.GetNames<AboutOwnerField>().Contains(fact.Field)), asked.Id);
            var said = string.Join('\n', asked.Talk.Select(turn => turn.Person));
            asked.Expected.Where(field => !Choices.Contains(field.Key)).SelectMany(field => field.Value).SelectMany(value => value.Split(", "))
                .ShouldAllBe(part => said.Contains(part, StringComparison.OrdinalIgnoreCase), asked.Id);
        }
    }

    // A model that reads everything right must come out right, but for the known limits of the card: else the case or the card is wrong, not the model.
    [TestCaseSource(nameof(Ids))]
    public async Task A_model_that_reads_everything_right_leaves_only_the_known_limits_of_the_card(string id)
    {
        var asked = KnowMeCaseFile.Load().Single(found => found.Id == id);
        var provider = new KnowMeProvider((request, _) => Task.FromResult(new LLMProviderResponse { Content = RightAnswer(asked, request) }), KnowMeRun.Calls(asked));

        var findings = await KnowMeRun.RunAsync(asked, provider, "none");

        findings.Where(finding => finding.Outcome != KnowMeOutcome.Right).Select(finding => (finding.Source, finding.Field))
            .ShouldBe((asked.CardLimit ?? []).Select(field => (KnowMeRun.Card, field)));
        findings.Count(finding => finding.Outcome == KnowMeOutcome.Right).ShouldBe((asked.Expected.Count * 2) + asked.Talk.Sum(turn => turn.Memory?.Length ?? 0));
        provider.Calls.ShouldBe(KnowMeRun.Calls(asked));
    }

    [Test]
    public void A_wrong_value_weighs_more_than_a_missing_one()
    {
        var asked = new KnowMeCase("x", [], new() { ["callName"] = ["Mira"], ["hobby"] = ["Lesen, Wandern"], ["homeTown"] = ["Musterdorf"] }, ["country"]);
        var prefill = AboutMePrefill.Empty with { HomeTown = "Beispielwil", Hobby = "wandern, Lesen", Country = "Schweiz", Gender = "male" };

        var findings = KnowMeJudge.Judge(KnowMeRun.Card, asked, prefill).ToList();

        findings.Select(finding => (finding.Field, finding.Outcome)).ShouldBe(
            [
                ("callName", KnowMeOutcome.Missing), ("gender", KnowMeOutcome.Wrong), ("homeTown", KnowMeOutcome.Wrong), ("hobby", KnowMeOutcome.Right),
            ],
            ignoreOrder: true);
        KnowMeJudge.Penalty(findings).ShouldBe(1 + (2 * KnowMeJudge.WrongWeight));
    }

    [Test]
    public void A_fact_the_message_does_not_say_is_wrong_and_one_beside_the_expected_ones_is_not()
    {
        KnowMeFact[] expected = [new("Hobby", ["wander"]), new(null, ["Bello"])];
        var named = new[] { Entry("Wandert gern", AboutOwnerField.Hobby), Entry("Geht oft raus", null), Entry("Wohnt in Musterdorf", AboutOwnerField.Town) };

        KnowMeJudge.Judge(KnowMeRun.Memory, expected, named).Select(finding => finding.Outcome)
            .ShouldBe([KnowMeOutcome.Right, KnowMeOutcome.Missing, KnowMeOutcome.Wrong]);
        KnowMeJudge.Judge(KnowMeRun.Memory, [], named).Count(finding => finding.Outcome == KnowMeOutcome.Wrong).ShouldBe(named.Length);
        KnowMeJudge.Judge(KnowMeRun.Memory, expected, null).ShouldAllBe(finding => finding.Outcome == KnowMeOutcome.Missing);
    }

    [Test]
    public async Task No_call_goes_out_beyond_the_plan()
    {
        var provider = new KnowMeProvider((_, _) => Task.FromResult(new LLMProviderResponse()), 1);
        await provider.ProcessAsync(new LLMProviderRequest());

        (await Should.ThrowAsync<InvalidOperationException>(() => provider.ProcessAsync(new LLMProviderRequest()))).Message.ShouldBe(KnowMeProvider.BeyondPlan);
        provider.Calls.ShouldBe(1);
    }

    [Test]
    public async Task The_plan_of_a_real_run()
    {
        var cases = KnowMeCaseFile.Load();
        var planned = cases.Sum(KnowMeRun.Calls);
        var provider = new KnowMeProvider((_, _) => Task.FromResult(new LLMProviderResponse()), planned);
        foreach (var asked in cases)
        {
            await KnowMeRun.RunAsync(asked, provider, "none");
        }

        provider.Calls.ShouldBe(planned);
        TestContext.Out.WriteLine(
            $"KNOW-ME plan: {cases.Count} conversations, {planned} model calls, {provider.SentChars} characters sent "
            + $"(roughly {provider.SentChars / CharsPerToken} tokens), at most {provider.OutputLimit} tokens back. Nothing was called.");
    }

    private static string RightAnswer(KnowMeCase asked, LLMProviderRequest request)
    {
        if (request.SystemPrompt == AboutMeModelTexts.Instructions)
        {
            return JsonSerializer.Serialize(asked.Expected.ToDictionary(field => field.Key, field => field.Value[0]));
        }

        request.SystemPrompt.ShouldBe(MemoryTexts.PassInstructions);
        var turn = asked.Talk.Last(turn => turn.Memory is not null && request.Message.Contains(turn.Person!, StringComparison.Ordinal));
        return JsonSerializer.Serialize(new
        {
            entries = turn.Memory!.Select(fact => new
            {
                kind = "Preference", text = fact.Says[0], quote = turn.Person, command = false, aboutOwner = true, aboutField = fact.Field,
            }),
        });
    }

    private static MemoryPassEntry Entry(string text, AboutOwnerField? field) =>
        new(MemoryPassKind.Preference, text, text, null, false, null, [], true, field);
}
