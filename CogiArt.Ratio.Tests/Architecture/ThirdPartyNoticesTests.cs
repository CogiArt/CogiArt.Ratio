// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using Shouldly;

namespace CogiArt.Ratio.Tests.Architecture;

/// <summary>
/// The notices of the libraries that run the embedding model lie beside the built app and name the tokenizer packages at the versions
/// of the project file.
/// </summary>
[TestFixture]
public partial class ThirdPartyNoticesTests
{
    private const string OwnNotices = "CogiArt.Ratio.THIRD-PARTY-NOTICES.txt";
    private const int TokenizerPackages = 5;

    [TestCase(OwnNotices, "Oniguruma")]
    [TestCase("ONNXRuntime.LICENSE.txt", "Microsoft Corporation")]
    [TestCase("ONNXRuntime.ThirdPartyNotices.txt", "THIRD PARTY SOFTWARE NOTICES")]
    public void The_notices_lie_beside_the_app(string file, string expected) => Beside(file).ShouldContain(expected);

    [Test]
    public void Every_tokenizer_package_is_named_with_its_version()
    {
        var project = File.ReadAllText(
            Path.Combine(RepositoryPaths.RepositoryRoot(), "CogiArt.Ratio.Api", "CogiArt.Ratio.Api.csproj"));
        var packages = TokenizerPackage().Matches(project);

        packages.Count.ShouldBe(TokenizerPackages);
        foreach (Match package in packages)
        {
            Beside(OwnNotices).ShouldContain($"{package.Groups["name"].Value} {package.Groups["version"].Value}");
        }
    }

    private static string Beside(string file) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, file));

    [GeneratedRegex("""Include="(?<name>Tokenizers\.DotNet[^"]*)" Version="(?<version>[^"]+)" """)]
    private static partial Regex TokenizerPackage();
}
