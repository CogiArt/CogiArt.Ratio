// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Domain.Constants;
using Shouldly;

namespace CogiArt.Ratio.Tests.Architecture;

/// <summary>
/// The question <c>ratio-connect</c> asks belongs to the tools that run without asking after the yes: it says what is read without asking,
/// what asks each time, and where the read text goes.
/// </summary>
[TestFixture]
public class ConnectQuestionTests
{
    private const string AppConf = "deploy/app.conf";
    private const string QuestionKey = "CONNECT_QUESTION_" + DictorConnection.App + "=";
    private const string AuditusQuestionKey = "CONNECT_QUESTION_" + AuditusConnection.App + "=";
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
    public void The_question_for_auditus_says_that_ratio_only_reads_and_what_is_masked()
    {
        var question = Line(AuditusQuestionKey);

        question.ShouldContain("reads your notes, your accounts");
        question.ShouldContain("subjects of failed messages and bulk mail");
        question.ShouldContain("WITHOUT asking");
        question.ShouldContain("masks the names and addresses it recognizes; names in the text of a note or in a subject can stay readable");
        question.ShouldContain("changes nothing");
        question.ShouldContain("keeps recognized names with the conversation, so server backups contain them too");
        question.ShouldContain("A name you type yourself goes to that provider");
        question.ShouldContain("goes to the provider of the language model");
    }

    [Test]
    public void No_writing_tool_runs_without_asking()
    {
        DictorConnection.ReadingTools.Intersect(DictorJobProtocol.WriteTools).ShouldBeEmpty();
        DictorConnection.ReadingTools.Except(DictorConnection.Tools).ShouldBeEmpty();
    }

    [Test]
    public void The_setup_connects_dictor_auditus_and_visus() =>
        Line(ConnectsToKey).ShouldBe(ConnectsToKey + DictorConnection.App + "=/mcp " + AuditusConnection.App + "=/mcp " + VisusConnection.App + "=/mcp");

    private static string Line(string start) =>
        File.ReadLines(Path.Combine(Directory.GetParent(RepositoryPaths.ApiRoot())!.FullName, AppConf))
            .Single(line => line.StartsWith(start, StringComparison.Ordinal));
}
