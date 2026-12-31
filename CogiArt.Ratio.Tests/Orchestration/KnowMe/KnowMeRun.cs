// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Llm.Providers;
using CogiArt.Common.Api.McpClient.Run;
using CogiArt.Ratio.Api.Application.AboutMe;
using CogiArt.Ratio.Api.Application.Memory;
using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Domain.Memory;
using CogiArt.Ratio.Tests.Memory;
using Microsoft.Extensions.Logging.Abstractions;

namespace CogiArt.Ratio.Tests.Orchestration.KnowMe;

/// <summary>
/// Sends one conversation the way Ratio does, without a database: the memory pass for the messages that ask for it, then the reader of
/// «About me» with the sentences the pass left to it, then the card made of code and model.
/// </summary>
internal static class KnowMeRun
{
    internal const string Memory = "memory";
    internal const string Model = "model";
    internal const string Card = "card";

    /// <summary>The number of model calls a conversation needs.</summary>
    internal static int Calls(KnowMeCase asked) => 1 + asked.Talk.Count(turn => turn.Memory is not null);

    /// <param name="asked">The conversation</param>
    /// <param name="provider">Answers in place of, or from, a model</param>
    /// <param name="modelId">The provider's name of the model</param>
    internal static async Task<IReadOnlyList<KnowMeFinding>> RunAsync(KnowMeCase asked, ILLMProvider provider, string modelId)
    {
        var llms = new OneModelFactory(new ConfiguredLlm(provider, modelId));
        var pass = new MemoryPass(null!, llms, TimeProvider.System, null!, null!, NullLogger<MemoryPass>.Instance);
        var messages = asked.Talk.Select(Message).ToList();
        var findings = new List<KnowMeFinding>();
        var left = new List<OwnerFactQuote>();
        for (var index = 0; index < messages.Count; index++)
        {
            if (asked.Talk[index].Memory is not { } expected)
            {
                continue;
            }

            var until = messages.Take(index + 1).ToList();
            var input = MemoryPassInputBuilder.Build(
                until.Where(message => message.Role == RunMessageRole.Owner).Select(message => message.Segments).ToList(), [], []);
            var named = await pass.AskAsync(input, CancellationToken.None);
            findings.AddRange(KnowMeJudge.Judge(Memory, expected, named));
            var askedFields = GettingToKnow.AskedFields(until);
            left.AddRange((named ?? []).Where(entry => entry is { AboutField: not null, Command: false }
                    && (entry.AboutField is not (AboutOwnerField.Occupation or AboutOwnerField.Hobby) || askedFields.Contains(entry.AboutField.Value)))
                .Select(entry => new OwnerFactQuote(entry.AboutField!.Value, entry.Quote)));
        }

        var model = await new AboutMeModelReader(llms, TimeProvider.System, NullLogger<AboutMeModelReader>.Instance)
            .ReadAsync(messages, left, CancellationToken.None);
        findings.AddRange(KnowMeJudge.Judge(Model, asked, model));
        findings.AddRange(KnowMeJudge.Judge(Card, asked, AboutMePrefillReader.Read(messages, left, model)));
        return findings;
    }

    private static RunMessageView Message(KnowMeTurn turn) => turn.Person is { } said
        ? new RunMessageView(RunMessageRole.Owner, said, [new MessageSegment(MessageSegmentKind.Speech, said)])
        : new RunMessageView(RunMessageRole.Assistant, turn.Ratio ?? string.Empty, []);
}
