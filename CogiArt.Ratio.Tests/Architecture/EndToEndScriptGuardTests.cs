// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Shouldly;

namespace CogiArt.Ratio.Tests.Architecture;

/// <summary>
/// The end-to-end script (scripts/e2e-dictor.ps1) starts its throwaway apps away from the owner's running services: Ratio and Dictor
/// each get their own speech-service address (without it Ratio would take the default of appsettings.json, the running Klacks.Stt)
/// and their own data root (without it the throwaway Ratio would overwrite the instance secret of the running one),
/// and the default Dictor folder is found beside the main working copy, also when the script runs from a git worktree.
/// </summary>
[TestFixture]
public class EndToEndScriptGuardTests
{
    private const string Script = "e2e-dictor.ps1";
    private const string OwnSpeechAddress = "\"--Speech:LocalSttUrl=http://127.0.0.1:$UnusedSpeechPort/\"";

    [Test]
    public void Both_throwaway_apps_get_an_unused_speech_address()
    {
        Source().Split(OwnSpeechAddress).Length.ShouldBe(3);
    }

    [Test]
    public void Both_throwaway_apps_get_their_own_data_root()
    {
        var source = Source();

        source.ShouldContain("\"--Dictor:DataRoot=$dictorData\"");
        source.ShouldContain("\"--Ratio:DataRoot=$ratioData\"");
    }

    [Test]
    public void The_default_dictor_folder_is_beside_the_main_working_copy()
    {
        Source().ShouldContain("--git-common-dir");
    }

    private static string Source() =>
        File.ReadAllText(Path.Combine(RepositoryPaths.RepositoryRoot(), "scripts", Script));
}
