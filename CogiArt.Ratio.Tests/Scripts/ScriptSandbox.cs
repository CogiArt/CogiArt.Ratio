// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using CogiArt.Ratio.Tests.Architecture;

namespace CogiArt.Ratio.Tests.Scripts;

/// <summary>
/// A throwaway copy of the repository layout the start scripts work in: the real scripts, a fake UI folder and fake node, npm and
/// dotnet commands that are the only ones on PATH. The web request of the scripts is replaced by one that always fails, so a Ratio
/// running on this PC is never asked. Nothing outside the sandbox folder is written and nothing is downloaded.
/// </summary>
internal sealed class ScriptSandbox : IDisposable
{
    internal const string PowerShell = "pwsh";
    internal const string WindowsPowerShell = "powershell";

    private const string Harness = "harness.ps1";
    private static readonly TimeSpan Timeout = TimeSpan.FromMinutes(2);

    internal ScriptSandbox()
    {
        Root = Directory.CreateTempSubdirectory("ratio-scripts-").FullName;
        Bin = Folder("bin");
        Folder("scripts");
        foreach (var script in Directory.GetFiles(System.IO.Path.Combine(RepositoryPaths.RepositoryRoot(), "scripts"), "*.ps1"))
        {
            File.Copy(script, Path("scripts", System.IO.Path.GetFileName(script)));
        }

        Write(Path("CogiArt.Ratio.Api", "appsettings.json"), "{}");
        Write(Path("CogiArt.Ratio.Ui", "package.json"), """{ "engines": { "node": "^22.22.3 || ^24.15.0" } }""");
        Node("24.15.0");
        Tool("npm", """
            @echo off
            echo %*>>"%~dp0..\npm.log"
            if "%1"=="ci" ( mkdir node_modules 2>nul & exit /b 0 )
            exit /b %FAKE_BUILD_EXIT%
            """);
        Write(Path(Harness), """
            param([string]$Script)
            $PSStyle.OutputRendering = 'PlainText'
            function global:Invoke-WebRequest { throw 'offline' }
            & $Script @args
            exit $LASTEXITCODE
            """);
    }

    internal string Root { get; }

    internal string Bin { get; }

    internal Dictionary<string, string> Environment { get; } = [];

    internal string Path(params string[] parts) => System.IO.Path.Combine([Root, .. parts]);

    internal string Folder(params string[] parts) => Directory.CreateDirectory(Path(parts)).FullName;

    internal void Write(string path, string content)
    {
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
    }

    internal void Tool(string name, string body) => Write(System.IO.Path.Combine(Bin, name + ".cmd"), body.ReplaceLineEndings("\r\n"));

    internal void Node(string version) => Tool("node", $"@echo v{version}");

    internal void WithSubmodule() => Write(Path("common", "CogiArt.Common", "CogiArt.Common.Ui", "package.json"), "{}");

    internal void WithBuiltUi() => Write(Path("CogiArt.Ratio.Api", "wwwroot", "index.html"), string.Empty);

    internal string NpmLog() => File.Exists(Path("npm.log")) ? File.ReadAllText(Path("npm.log")) : string.Empty;

    internal ScriptRun Start(params string[] arguments) =>
        Run(PowerShell, ["-File", Path(Harness), Path("scripts", "start-ratio.ps1"), .. arguments]);

    internal ScriptRun Command(string command) => Run(PowerShell, ["-Command", "$PSStyle.OutputRendering='PlainText'; " + command]);

    internal ScriptRun Run(string shell, params string[] arguments)
    {
        var info = new ProcessStartInfo(shell)
        {
            WorkingDirectory = Root,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        foreach (var argument in (string[])["-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", .. arguments])
        {
            info.ArgumentList.Add(argument);
        }

        var system = System.Environment.GetFolderPath(System.Environment.SpecialFolder.System);
        info.Environment["PATH"] = Bin + ";" + system;
        info.Environment["Speech__LocalSttUrl"] = string.Empty;
        info.Environment.Remove("PSModulePath");
        foreach (var (name, value) in Environment)
        {
            info.Environment[name] = value;
        }

        using var process = Process.Start(info)!;
        process.StandardInput.Close();
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        if (!process.WaitForExit(Timeout))
        {
            process.Kill(entireProcessTree: true);
            Assert.Fail("The script did not end in time.");
        }

        return new ScriptRun(process.ExitCode, output.Result + error.Result);
    }

    public void Dispose()
    {
        try
        {
            foreach (var link in Directory.EnumerateDirectories(Root, "*", new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = 0 })
                         .Where(folder => new DirectoryInfo(folder).LinkTarget is not null).ToList())
            {
                Directory.Delete(link);
            }

            Directory.Delete(Root, recursive: true);
        }
        catch (IOException)
        {
            TestContext.Out.WriteLine("Sandbox left behind: " + Root);
        }
        catch (UnauthorizedAccessException)
        {
            TestContext.Out.WriteLine("Sandbox left behind: " + Root);
        }
    }
}
