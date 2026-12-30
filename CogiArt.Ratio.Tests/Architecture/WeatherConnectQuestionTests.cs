// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Shouldly;

namespace CogiArt.Ratio.Tests.Architecture;

/// <summary>
/// The question <c>ratio-connect visus</c> asks says what is read without asking, that the place and the forecast go to the provider of
/// the language model, that the warnings are read without asking and go to no provider, and that every search is asked for.
/// </summary>
[TestFixture]
public class WeatherConnectQuestionTests
{
    [Test]
    public void The_question_says_what_the_yes_allows()
    {
        var question = Line("CONNECT_QUESTION_visus=");

        question.ShouldContain("WITHOUT asking");
        question.ShouldContain("name of the place");
        question.ShouldContain("provider of the language model");
        question.ShouldContain("before EACH search");
        question.ShouldContain("search service");
        question.ShouldContain("severe-weather warnings for that place WITHOUT asking you");
        question.ShouldContain("shows you the official text itself; none of it goes to that provider");
    }

    [Test]
    public void The_setup_connects_visus() => Line("CONNECTS_TO=").Split('=', 2)[1].Split(' ').ShouldContain("visus=/mcp");

    private static string Line(string start) =>
        File.ReadLines(Path.Combine(Directory.GetParent(RepositoryPaths.ApiRoot())!.FullName, "deploy/app.conf"))
            .Single(line => line.StartsWith(start, StringComparison.Ordinal));
}
