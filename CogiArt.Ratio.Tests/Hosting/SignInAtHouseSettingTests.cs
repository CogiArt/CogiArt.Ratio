// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using CogiArt.Ratio.Api.Infrastructure.Common;
using CogiArt.Ratio.Tests.Architecture;
using Microsoft.Extensions.Configuration;
using Shouldly;

namespace CogiArt.Ratio.Tests.Hosting;

/// <summary>
/// The one setting that hands the owner's sign-in to the house: off as shipped, because Ratio also runs alone, and named in
/// <c>deploy/app.conf</c>, where the server scripts turn it on when they join Ratio to the house and off on the way back.
/// </summary>
[TestFixture]
public class SignInAtHouseSettingTests
{
    private const string EnvironmentSeparator = "__";
    private const string ConfLine = "HOUSE_SIGN_IN_SETTING=";
    private const string SettingsFile = "appsettings.json";

    [Test]
    public void As_shipped_ratio_keeps_its_own_sign_in() =>
        SignsInAtHouse(new ConfigurationBuilder().AddJsonFile(Path.Combine(RepositoryPaths.ApiRoot(), SettingsFile)).Build()).ShouldBeFalse();

    [TestCase("true", true)]
    [TestCase("false", false)]
    [TestCase(null, false)]
    public void The_setting_alone_decides(string? value, bool expected) => SignsInAtHouse(Settings(value)).ShouldBe(expected);

    [Test]
    public void A_value_that_is_neither_does_not_start_an_open_app() =>
        Should.Throw<InvalidOperationException>(() => SignsInAtHouse(Settings("yes")));

    [Test]
    public void The_server_scripts_know_the_setting_by_its_name()
    {
        var conf = File.ReadAllLines(Path.Combine(RepositoryPaths.RepositoryRoot(), "deploy", "app.conf"));

        conf.ShouldContain(ConfLine + RatioCommonSettings.SignInAtHouseKey.Replace(ConfigurationPath.KeyDelimiter, EnvironmentSeparator, StringComparison.Ordinal));
    }

    private static bool SignsInAtHouse(IConfiguration configuration)
    {
        var options = new CogiArtCommonOptions();
        RatioCommonSettings.Apply(options, configuration);
        return options.Auth.SignInAtHouse;
    }

    private static IConfiguration Settings(string? value) =>
        new ConfigurationBuilder().AddInMemoryCollection([KeyValuePair.Create(RatioCommonSettings.SignInAtHouseKey, value)]).Build();
}
