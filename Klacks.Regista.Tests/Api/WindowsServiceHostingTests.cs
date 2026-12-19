// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Regista.Api.Presentation.Hosting;
using Shouldly;

namespace Klacks.Regista.Tests.Api;

/// <summary>
/// Only a start by the service control manager moves the content root to the application folder; a console, <c>dotnet run</c> or a
/// test keeps the default (the working folder), and a test run is never a Windows service.
/// </summary>
[TestFixture]
public class WindowsServiceHostingTests
{
    private static readonly string[] Arguments = ["--some", "value"];

    [Test]
    public void A_service_gets_the_application_folder_as_content_root()
    {
        var options = WindowsServiceHosting.CreateOptions(Arguments, isWindowsService: true, AppContext.BaseDirectory);

        options.ContentRootPath.ShouldBe(AppContext.BaseDirectory);
        options.Args.ShouldBe(Arguments);
    }

    [Test]
    public void A_console_start_keeps_the_default_content_root()
    {
        var options = WindowsServiceHosting.CreateOptions(Arguments, isWindowsService: false, AppContext.BaseDirectory);

        options.ContentRootPath.ShouldBeNull();
        options.Args.ShouldBe(Arguments);
    }

    [Test]
    public void A_test_run_is_not_a_windows_service()
    {
        WindowsServiceHosting.IsWindowsService().ShouldBeFalse();
    }
}
