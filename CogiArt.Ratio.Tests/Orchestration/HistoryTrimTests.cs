// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Llm.Providers;
using CogiArt.Ratio.Api.Application.Orchestration;
using Shouldly;

namespace CogiArt.Ratio.Tests.Orchestration;

/// <summary>A carried conversation is cut from the front in whole exchanges; a tool call never loses its result.</summary>
[TestFixture]
public class HistoryTrimTests
{
    private static readonly List<LLMMessage> History =
    [
        User("first " + new string('a', 400)),
        Assistant("[Tool calls: x]"),
        User(OrchestrationTexts.ToolResultsHeader + new string('b', 400)),
        Assistant("first answer"),
        User("second"),
        Assistant("second answer"),
    ];

    [TestCase(10_000, 6)]
    [TestCase(150, 2)]
    [TestCase(4, 2)]
    [TestCase(1, 0)]
    public void Only_whole_exchanges_that_fit_are_kept(int maxTokens, int kept)
    {
        var result = HistoryTrim.Within(History, maxTokens);

        result.ShouldBe(History.Skip(History.Count - kept));
    }

    [Test]
    public void A_start_inside_an_exchange_is_dropped_too()
    {
        HistoryTrim.Within(History.Skip(2).ToList(), 10_000).ShouldBe(History.Skip(4));
    }

    private static LLMMessage User(string content) => new() { Role = "user", Content = content };

    private static LLMMessage Assistant(string content) => new() { Role = "assistant", Content = content };
}
