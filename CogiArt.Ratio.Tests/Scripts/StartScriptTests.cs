// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using Shouldly;

namespace CogiArt.Ratio.Tests.Scripts;

/// <summary>
/// The first start of Ratio on a new PC (scripts/start-ratio.ps1 and start-checks.ps1): too old PowerShell, missing submodule and
/// unfitting Node.js end in one sentence; packages are installed again after a Node.js change only when the script installed them
/// itself, never through a junction; a start that fails on the database says why without showing secrets.
/// </summary>
[TestFixture]
[Platform("Win")]
public class StartScriptTests
{
    private const string Stamp = ".cogiart-node-version";
    private const string Secret = "s3cret-in-log";

    private ScriptSandbox _sandbox = null!;

    [SetUp]
    public void SetUp() => _sandbox = new ScriptSandbox();

    [TearDown]
    public void TearDown() => _sandbox.Dispose();

    [Test]
    public void Windows_PowerShell_is_told_to_use_PowerShell_7()
    {
        _sandbox.WithSubmodule();

        var run = _sandbox.Run(ScriptSandbox.WindowsPowerShell, "-File", _sandbox.Path("scripts", "start-ratio.ps1"));

        run.ExitCode.ShouldNotBe(0);
        run.Output.ShouldContain("PowerShell 7");
        run.Output.ShouldContain("pwsh -File scripts\\start-ratio.ps1");
        run.Output.ShouldNotContain("AsHashtable");
    }

    [Test]
    public void An_empty_submodule_is_named_with_the_command_that_fills_it()
    {
        var run = _sandbox.Start();

        run.ExitCode.ShouldNotBe(0);
        run.Output.ShouldContain("git submodule update --init --recursive");
        _sandbox.NpmLog().ShouldBeEmpty();
    }

    [Test]
    public void An_unfitting_Node_version_stops_before_npm_and_names_the_required_one()
    {
        _sandbox.WithSubmodule();
        _sandbox.Node("20.10.0");

        var run = _sandbox.Start();

        run.ExitCode.ShouldNotBe(0);
        run.Output.ShouldContain("20.10.0");
        run.Output.ShouldContain("22.22.3");
        run.Output.ShouldContain("24.15.0");
        _sandbox.NpmLog().ShouldBeEmpty();
    }

    [Test]
    public void Packages_the_script_installed_are_installed_again_after_a_Node_change()
    {
        _sandbox.WithSubmodule();
        _sandbox.Write(Modules(Stamp), "20.10.0");
        _sandbox.Write(Modules("old", "old.txt"), "old");

        _sandbox.Start();

        File.Exists(Modules("old", "old.txt")).ShouldBeFalse();
        _sandbox.NpmLog().ShouldContain("ci");
        File.ReadAllText(Modules(Stamp)).Trim().ShouldBe("24.15.0");
    }

    [Test]
    public void Packages_of_the_same_Node_version_are_kept()
    {
        _sandbox.WithSubmodule();
        _sandbox.Write(Modules(Stamp), "24.15.0");
        _sandbox.Write(Modules("kept.txt"), "kept");

        _sandbox.Start();

        File.Exists(Modules("kept.txt")).ShouldBeTrue();
        _sandbox.NpmLog().ShouldNotContain("ci");
    }

    [Test]
    public void Packages_somebody_else_installed_are_never_deleted()
    {
        _sandbox.WithSubmodule();
        _sandbox.Write(Modules("kept.txt"), "kept");
        _sandbox.Environment["FAKE_BUILD_EXIT"] = "1";

        var run = _sandbox.Start();

        run.ExitCode.ShouldNotBe(0);
        File.Exists(Modules("kept.txt")).ShouldBeTrue();
        _sandbox.NpmLog().ShouldNotContain("ci");
        run.Output.ShouldContain("delete");
        run.Output.ShouldContain("node_modules");
    }

    [Test]
    public void A_node_modules_that_is_a_junction_is_left_alone()
    {
        _sandbox.WithSubmodule();
        var target = _sandbox.Folder("elsewhere");
        _sandbox.Write(Path.Combine(target, Stamp), "20.10.0");
        _sandbox.Write(Path.Combine(target, "kept.txt"), "kept");
        Junction(_sandbox.Path("CogiArt.Ratio.Ui", "node_modules"), target);

        _sandbox.Start();

        File.Exists(Path.Combine(target, "kept.txt")).ShouldBeTrue();
        _sandbox.NpmLog().ShouldNotContain("ci");
    }

    [Test]
    public void Deleting_old_packages_does_not_follow_a_junction_inside()
    {
        _sandbox.WithSubmodule();
        var target = _sandbox.Folder("elsewhere");
        _sandbox.Write(Path.Combine(target, "kept.txt"), "kept");
        _sandbox.Write(Modules(Stamp), "20.10.0");
        Junction(Modules("linked"), target);

        _sandbox.Start();

        Directory.Exists(Modules("linked")).ShouldBeFalse();
        File.Exists(Path.Combine(target, "kept.txt")).ShouldBeTrue();
    }

    [Test]
    public void A_refused_sign_in_is_said_in_one_sentence_without_secrets()
    {
        FailingApi("Npgsql.PostgresException (0x80004005): 28P01: password authentication failed for user \"postgres\"");

        var run = _sandbox.Start();

        run.ExitCode.ShouldNotBe(0);
        run.Output.ShouldContain("refused the sign-in");
        run.Output.ShouldContain("ratio-api.log.err");
        run.Output.ShouldNotContain(Secret);
    }

    [Test]
    public void An_unreachable_database_is_said_with_its_port_and_the_log_file()
    {
        var port = FreePort();
        FailingApi($"Npgsql.NpgsqlException (0x80004005): Failed to connect to 127.0.0.1:{port}");

        var run = _sandbox.Start();

        run.ExitCode.ShouldNotBe(0);
        run.Output.ShouldContain("database");
        run.Output.ShouldContain(port.ToString());
        run.Output.ShouldContain("ratio-api.log.err");
        run.Output.ShouldNotContain(Secret);
    }

    [TestCase(true, "wrong port")]
    [TestCase(false, "not reachable")]
    public void A_wrong_port_is_told_apart_from_a_database_that_is_not_there(bool anotherPortAnswers, string expected)
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var answering = ((IPEndPoint)listener.LocalEndpoint).Port;
        var log = _sandbox.Path("api.log.err");
        _sandbox.Write(log, $"Failed to connect to 127.0.0.1:{FreePort()}");

        var run = _sandbox.Command(
            $". '{_sandbox.Path("scripts", "start-checks.ps1")}'; " +
            $"Get-DatabaseProblem -LogPath '{log}' -OtherPorts {(anotherPortAnswers ? answering : FreePort())}");

        run.Output.ShouldContain(expected);
    }

    [Test]
    public void A_port_that_does_not_answer_like_PostgreSQL_is_named()
    {
        FailingApi("Unhandled exception. Npgsql.NpgsqlException (0x80004005): The operation has timed out");

        var run = _sandbox.Start();

        run.Output.ShouldContain("does not answer like PostgreSQL");
    }

    [Test]
    public void Another_failure_names_both_log_files()
    {
        FailingApi("Unhandled exception. System.InvalidOperationException: something else");

        var run = _sandbox.Start();

        run.ExitCode.ShouldNotBe(0);
        run.Output.ShouldContain("ratio-api.log.err");
    }

    private string Modules(params string[] parts) => _sandbox.Path(["CogiArt.Ratio.Ui", "node_modules", .. parts]);

    private void FailingApi(string error)
    {
        _sandbox.WithSubmodule();
        _sandbox.WithBuiltUi();
        _sandbox.Write(_sandbox.Path("error.txt"), $"{error}{Environment.NewLine}Host=localhost;Password={Secret}");
        _sandbox.Tool("dotnet", """
            @echo off
            type "%~dp0..\error.txt" 1>&2
            exit /b 1
            """);
    }

    private static int FreePort()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }

    private static void Junction(string link, string target)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(link)!);
        using var process = Process.Start(new ProcessStartInfo("cmd", $"/c mklink /J \"{link}\" \"{target}\"") { RedirectStandardOutput = true })!;
        process.WaitForExit();
        process.ExitCode.ShouldBe(0);
    }
}
