// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using Shouldly;

namespace Klacks.Regista.Tests.Architecture;

/// <summary>
/// At most one top-level class, record, struct, interface or enum per file, and the file is named after it (<c>Name.cs</c>, or
/// <c>Name{T1,T2}.cs</c> for a generic type). Every file uses a file-scoped namespace, so a top-level type starts at the first column;
/// delegates are not counted. Migrations are generated and excluded.
/// </summary>
[TestFixture]
public partial class OneTypePerFileGuardTests
{
    private const string GenericOpen = "{";
    private const string GenericClose = "}";
    private const string GenericSeparator = ",";
    private const char GenericAngleOpen = '<';
    private const char GenericAngleClose = '>';

    [Test]
    public void Every_source_file_holds_at_most_one_top_level_type_named_like_the_file()
    {
        var offenders = RepositoryPaths.AllSourceFiles()
            .Select(path => (Path: path, Problem: FindProblem(File.ReadAllText(path), Path.GetFileNameWithoutExtension(path))))
            .Where(result => result.Problem is not null)
            .Select(result => $"{RepositoryPaths.Relative(result.Path)}: {result.Problem}")
            .ToList();

        offenders.ShouldBeEmpty();
    }

    [Test]
    public void The_guard_detects_two_types_in_one_file()
    {
        FindProblem("public class A\n{\n}\n\ninternal sealed record B(int X);\n", "A").ShouldNotBeNull();
    }

    [Test]
    public void The_guard_detects_a_type_in_a_wrongly_named_file()
    {
        FindProblem("public interface IThing;\n", "Thing").ShouldNotBeNull();
    }

    [TestCase("public interface IRequestHandler<in TRequest, TResponse>\n{\n}\n", "IRequestHandler{TRequest,TResponse}")]
    [TestCase("public interface IRequestHandler<in TRequest>;\n", "IRequestHandler")]
    [TestCase("public delegate Task<T> Next<T>();\n\npublic interface IBehavior\n{\n    private class Nested;\n}\n", "IBehavior")]
    public void The_guard_accepts_one_type_named_like_the_file(string source, string fileName)
    {
        FindProblem(source, fileName).ShouldBeNull();
    }

    private static string? FindProblem(string source, string fileName)
    {
        var types = TopLevelType().Matches(source).ToList();
        if (types.Count > 1)
        {
            return $"{types.Count} top-level types";
        }

        if (types.Count == 0)
        {
            return null;
        }

        var name = types[0].Groups["name"].Value;
        var parameters = types[0].Groups["generics"].Value
            .Trim(GenericAngleOpen, GenericAngleClose)
            .Split(GenericSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(parameter => parameter.Split(' ', StringSplitOptions.RemoveEmptyEntries)[^1])
            .ToList();
        var genericName = parameters.Count == 0 ? name : name + GenericOpen + string.Join(GenericSeparator, parameters) + GenericClose;
        return fileName == name || fileName == genericName ? null : $"type {name} in a file named {fileName}";
    }

    [GeneratedRegex(
        @"^(?:(?:public|internal|private|protected|file|sealed|static|abstract|partial|readonly|ref|unsafe|new)\s+)*(?:record\s+struct|record\s+class|class|record|struct|interface|enum)\s+(?<name>[A-Za-z_][A-Za-z0-9_]*)(?<generics><[^>]*>)?",
        RegexOptions.Multiline)]
    private static partial Regex TopLevelType();
}
