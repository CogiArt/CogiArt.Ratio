// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Xml.Linq;
using Shouldly;

namespace Klacks.Regista.Tests.Architecture;

/// <summary>
/// Hard rule: Regista never sends, publishes or deletes anything in the owner's name and has no mail, messenger or social channel of its
/// own. No API source file (Regista's and the compiled-in Klacks.Common library) names mail, chat or messenger code, and the API project
/// references only allow-listed packages; the library project brings none outside the list. Regista may reach other apps only through the
/// McpClient area of the library, whose writing tools always wait for the owner's click (<c>OwnerConfirmationGuardTests</c>).
/// Microsoft.Extensions.Hosting.WindowsServices 10.0.16 (MIT, Windows service hosting for the installer, 2026-12-19, same version as
/// Pennino and Distill) depends only on Microsoft.Extensions.Hosting, Logging.EventLog and System.ServiceProcess.ServiceController: no network.
/// </summary>
[TestFixture]
public class NoSendCodeGuardTests
{
    private const string ApiProjectFile = "Klacks.Regista.Api.csproj";
    private const string CommonApiProjectFile = "Klacks.Common.Api.csproj";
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

    private static readonly string[] AllowedPackages =
    [
        "EFCore.NamingConventions",
        "Microsoft.EntityFrameworkCore",
        "Microsoft.EntityFrameworkCore.Design",
        "Microsoft.EntityFrameworkCore.Relational",
        "Microsoft.Extensions.Hosting.WindowsServices",
        "ModelContextProtocol.AspNetCore",
        "Npgsql.EntityFrameworkCore.PostgreSQL",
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
    public void The_klacks_common_api_library_brings_no_package_outside_the_allow_list()
    {
        var packages = PackagesOf(Path.Combine(RepositoryPaths.CommonApiRoot(), CommonApiProjectFile));

        packages.ShouldNotBeEmpty();
        packages.ShouldBeSubsetOf(AllowedPackages);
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
