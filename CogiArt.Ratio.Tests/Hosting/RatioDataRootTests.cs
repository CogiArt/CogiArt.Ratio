// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Infrastructure.Security;
using CogiArt.Ratio.Api.Infrastructure.Storage;
using Microsoft.Extensions.Configuration;
using Shouldly;

namespace CogiArt.Ratio.Tests.Hosting;

/// <summary>
/// The key ring follows <c>Ratio:DataRoot</c> under the fixed name <c>keyring</c>; without it it stays where it was
/// (<c>%LOCALAPPDATA%\CogiArt.Ratio\keyring</c>), and <c>Security:KeyRingPath</c> still wins. Paths are only compared, never created,
/// so no test touches the owner's real folders.
/// </summary>
[TestFixture]
public class RatioDataRootTests
{
    private static readonly string DataRoot = Path.Combine(Path.GetTempPath(), "ratio-data-root-never-created");
    private static readonly string Specific = Path.Combine(Path.GetTempPath(), "ratio-specific-never-created");
    private static readonly string DevelopmentRoot = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CogiArt.Ratio");

    [Test]
    public void Without_a_setting_the_data_root_is_the_development_folder()
    {
        RatioDataRoot.Resolve(null).ShouldBe(DevelopmentRoot);
        RatioDataRoot.Resolve("  ").ShouldBe(DevelopmentRoot);
    }

    [Test]
    public void A_relative_data_root_is_made_absolute()
    {
        RatioDataRoot.Resolve("relative-data").ShouldBe(Path.GetFullPath("relative-data"));
    }

    [Test]
    public void Without_any_setting_the_key_ring_keeps_its_development_path()
    {
        DataProtectionSetup.ResolveKeyRingPath(Configuration([])).ShouldBe(Path.Combine(DevelopmentRoot, "keyring"));
    }

    [Test]
    public void With_a_data_root_the_key_ring_lives_below_it()
    {
        DataProtectionSetup.ResolveKeyRingPath(Configuration(new() { [RatioDataRoot.Key] = DataRoot }))
            .ShouldBe(Path.Combine(DataRoot, RatioDataRoot.KeyRingFolder));
    }

    [Test]
    public void The_specific_key_ring_setting_wins_over_the_data_root()
    {
        var configuration = Configuration(new() { [RatioDataRoot.Key] = DataRoot, [DataProtectionSetup.KeyRingPathKey] = Specific });

        DataProtectionSetup.ResolveKeyRingPath(configuration).ShouldBe(Specific);
    }

    private static IConfiguration Configuration(Dictionary<string, string?> values) =>
        new ConfigurationBuilder().AddInMemoryCollection(values).Build();
}
