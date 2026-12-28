// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Xml.Linq;
using Shouldly;

namespace CogiArt.Ratio.Tests.Architecture;

/// <summary>
/// Hard rule: Ratio never sends, publishes or deletes anything in the owner's name and has no mail, messenger or social channel of its
/// own. No API source file (Ratio's and the compiled-in CogiArt.Common library) names mail, chat or messenger code, and the API project
/// references only allow-listed packages; the library project brings none outside the list. Ratio may reach other apps only through the
/// McpClient area of the library, whose writing tools always wait for the owner's click (<c>OwnerConfirmationGuardTests</c>).
/// Microsoft.Extensions.Hosting.WindowsServices 10.0.16 (MIT, Windows service hosting for the installer, 2026-12-19, same version as
/// Dictor and Auditus) depends only on Microsoft.Extensions.Hosting, Logging.EventLog and System.ServiceProcess.ServiceController: no network.
/// Microsoft.ML.OnnxRuntime 1.31.0 and Tokenizers.DotNet 1.4.1 with its native runtimes (MIT, the local embedding model,
/// 2026-12-28): Ratio's tokenizer reads a file from disk, but the package also contains a downloader, which no source file may call
/// (<c>OutboundHttpGuardTests</c>). ONNX Runtime's official build has telemetry: on Linux it is off as ONNX Runtime documents it (not
/// verified by Ratio with a capture) once <c>ORT_DISABLE_TELEMETRY</c> is set before the runtime initialises
/// (<c>OnnxRuntimeTelemetry</c>); the Windows libraries of 1.31.0 do not read that variable and write events to Windows event tracing.
/// </summary>
[TestFixture]
public class NoSendCodeGuardTests
{
    private const string ApiProjectFile = "CogiArt.Ratio.Api.csproj";
    private const string CommonApiProjectFile = "CogiArt.Common.Api.csproj";
    private const string PackageReferenceElement = "PackageReference";
    private const string IncludeAttribute = "Include";

    private static readonly string[] ForbiddenTokens =
    [
        "SmtpClient",
        "MailKit",
        "ImapClient",
        "SendMessage",
        "sendMessage",
        "WTelegram",
        "SlackNet",
        "System.Net.Mail",
        "SendNotification",
    ];

    /// <summary>What the library brings on its own, for passkeys; the app project names none of these.</summary>
    private static readonly string[] LibraryOnlyPackages = ["Fido2"];

    private static readonly string[] AllowedPackages =
    [
        "EFCore.NamingConventions",
        "Microsoft.EntityFrameworkCore",
        "Microsoft.EntityFrameworkCore.Design",
        "Microsoft.EntityFrameworkCore.Relational",
        "Microsoft.Extensions.Hosting.WindowsServices",
        "Microsoft.ML.OnnxRuntime",
        "ModelContextProtocol.AspNetCore",
        "Npgsql.EntityFrameworkCore.PostgreSQL",
        "Tokenizers.DotNet",
        "Tokenizers.DotNet.runtime.linux-arm64",
        "Tokenizers.DotNet.runtime.linux-x64",
        "Tokenizers.DotNet.runtime.win-arm64",
        "Tokenizers.DotNet.runtime.win-x64",
    ];

    [Test]
    public void No_api_source_file_references_send_code()
    {
        SourceTokenScan.ScanApi(ForbiddenTokens, []).ShouldBeEmpty();
    }

    [Test]
    public void The_api_project_references_only_allow_listed_packages()
    {
        PackagesOf(Path.Combine(RepositoryPaths.ApiRoot(), ApiProjectFile)).ShouldBe(AllowedPackages, ignoreOrder: true);
    }

    [Test]
    public void The_cogiart_common_api_library_brings_no_package_outside_the_allow_list()
    {
        var packages = PackagesOf(Path.Combine(RepositoryPaths.CommonApiRoot(), CommonApiProjectFile));

        packages.ShouldNotBeEmpty();
        packages.ShouldBeSubsetOf([.. AllowedPackages, .. LibraryOnlyPackages]);
    }

    [TestCase("using var client = new SmtpClient();", "SmtpClient")]
    [TestCase("using MailKit.Net.Imap;", "MailKit")]
    [TestCase("await bot.SendMessage(chat, text);", "SendMessage")]
    [TestCase("using System.Net.Mail;", "System.Net.Mail")]
    [TestCase("await server.SendNotificationAsync(method, payload);", "SendNotification")]
    public void The_guard_detects_a_forbidden_token(string source, string expected)
    {
        SourceTokenScan.Find(source, "Application/Services/Other.cs", ForbiddenTokens, []).ShouldContain(expected);
    }

    private static List<string> PackagesOf(string projectFile) =>
        XDocument.Load(projectFile).Descendants(PackageReferenceElement)
            .Select(element => element.Attribute(IncludeAttribute)?.Value ?? string.Empty)
            .ToList();
}
