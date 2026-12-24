// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Hosting;
using Shouldly;

namespace CogiArt.Ratio.Tests.Architecture;

/// <summary>
/// The server scripts ask a release only what its app.conf lists; a command Ratio does not handle would start a second server. The
/// library accepts <c>key-ring-check</c> without a check, and Ratio does not handle that command, so it must not be listed.
/// </summary>
[TestFixture]
public class ReleaseCommandsGuardTests
{
    private const string DeployFolder = "deploy";
    private const string ConfFile = "app.conf";
    private const string KeyRingCheck = "key-ring-check";

    [Test]
    public void The_release_lists_exactly_the_commands_ratio_handles()
    {
        var conf = File.ReadAllText(Path.Combine(RepositoryPaths.RepositoryRoot(), DeployFolder, ConfFile));

        KcReleaseCommandList.Problems(conf, RepositoryPaths.OwnApiSourceFiles().Select(File.ReadAllText).ToList()).ShouldBeEmpty();
        conf.ShouldNotContain(KeyRingCheck);
    }
}
