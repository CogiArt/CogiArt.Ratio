// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using CogiArt.Ratio.Api.Presentation.Hosting;
using CogiArt.Ratio.Tests.Architecture;
using Microsoft.Extensions.Configuration;
using Shouldly;

namespace CogiArt.Ratio.Tests.Hosting;

/// <summary>
/// Where a browser comes back to after the house: on this computer the one loopback address Ratio is bound to, on a server nothing of
/// its own, because the library takes the public origin.
/// </summary>
[TestFixture]
public class RatioReturnOriginTests
{
    private const string Hosts = "localhost;127.0.0.1";
    private const string ShippedOrigin = "http://127.0.0.1:5100";
    private const string SettingsFile = "appsettings.json";

    [Test]
    public void The_shipped_settings_lead_back_to_the_address_of_ratio()
    {
        var configuration = new ConfigurationBuilder().AddJsonFile(Path.Combine(RepositoryPaths.ApiRoot(), SettingsFile)).Build();
        var options = new CogiArtCommonOptions();

        RatioHostingSettings.Apply(options, configuration);

        options.AppLink.ReturnOrigin.ShouldBe(ShippedOrigin);
    }

    [TestCase("http://localhost:5100;http://127.0.0.1:6001/", Hosts, "http://127.0.0.1:6001")]
    [TestCase("http://localhost:5100", Hosts, null)]
    [TestCase("http://127.0.0.1:0", Hosts, null)]
    [TestCase("http://127.0.0.2:5100", "*", null)]
    [TestCase(ShippedOrigin, "example.test", null)]
    [TestCase(ShippedOrigin, null, null)]
    [TestCase(null, null, null)]
    public void Only_an_address_a_browser_keeps_is_a_return_origin(string? urls, string? hosts, string? expected) =>
        RatioReturnOrigin.Of(Settings((RatioReturnOrigin.UrlsKey, urls), (RatioReturnOrigin.AllowedHostsKey, hosts))).ShouldBe(expected);

    [Test]
    public void A_server_leaves_it_to_its_public_origin() =>
        RatioReturnOrigin.Of(Settings(
            (RatioReturnOrigin.UrlsKey, ShippedOrigin), (RatioReturnOrigin.AllowedHostsKey, Hosts), (RatioHostingMode.ModeKey, "Server")))
            .ShouldBeNull();

    private static IConfiguration Settings(params (string Key, string? Value)[] values) =>
        new ConfigurationBuilder().AddInMemoryCollection(values.Select(value => KeyValuePair.Create(value.Key, value.Value))).Build();
}
