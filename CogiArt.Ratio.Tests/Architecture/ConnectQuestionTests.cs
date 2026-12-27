// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Domain.Constants;
using Shouldly;

namespace CogiArt.Ratio.Tests.Architecture;

/// <summary>
/// The question <c>ratio-connect</c> asks belongs to the tools that run without asking after the yes: it says what is read without asking,
/// what asks each time, and where the read text goes. Auditus is not connected by a setup yet.
/// </summary>
[TestFixture]
public class ConnectQuestionTests
{
    private const string AppConf = "deploy/app.conf";
    private const string QuestionKey = "CONNECT_QUESTION_" + DictorConnection.App + "=";
    private const string ConnectsToKey = "CONNECTS_TO=";

    [Test]
    public void The_question_says_what_the_yes_allows()
    {
        var question = Line(QuestionKey);

        question.ShouldContain("reads");
        question.ShouldContain("WITHOUT asking");
        question.ShouldContain("writes or revises");
        question.ShouldContain("EACH time");
        question.ShouldContain("language model");
    }

    [Test]
    public void No_writing_tool_runs_without_asking()
    {
        DictorConnection.ReadingTools.Intersect(DictorJobProtocol.WriteTools).ShouldBeEmpty();
        DictorConnection.ReadingTools.Except(DictorConnection.Tools).ShouldBeEmpty();
    }

    [Test]
    public void The_setup_connects_dictor() =>
        Line(ConnectsToKey)[ConnectsToKey.Length..].Split(' ').ShouldContain(DictorConnection.App + "=/mcp");

    private static string Line(string start) =>
        File.ReadLines(Path.Combine(Directory.GetParent(RepositoryPaths.ApiRoot())!.FullName, AppConf))
            .Single(line => line.StartsWith(start, StringComparison.Ordinal));
}
