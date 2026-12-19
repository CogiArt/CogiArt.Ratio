// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.Extensions.Hosting.WindowsServices;

namespace Klacks.Regista.Api.Presentation.Hosting;

/// <summary>
/// Lets the API run as the Windows service <see cref="ServiceName"/> without changing any other way it starts. The service control
/// manager starts a service with <c>C:\Windows\System32</c> as its working folder, so only then the content root (configuration files,
/// <c>wwwroot</c>) becomes the application folder; a start from a console, by <c>dotnet run</c> or by a test keeps the default (the
/// working folder). The service lifetime itself comes from <see cref="AddRegistaWindowsService"/>, which does nothing outside a Windows
/// service.
/// </summary>
public static class WindowsServiceHosting
{
    public const string ServiceName = "KlacksRegista";

    /// <summary>The builder options for this start.</summary>
    /// <param name="args">The command line arguments of the process</param>
    /// <param name="isWindowsService">True when the process was started by the service control manager</param>
    /// <param name="applicationFolder">The folder of the application files, the content root of a service</param>
    public static WebApplicationOptions CreateOptions(string[] args, bool isWindowsService, string applicationFolder) => new()
    {
        Args = args,
        ContentRootPath = isWindowsService ? applicationFolder : null,
    };

    public static bool IsWindowsService() => WindowsServiceHelpers.IsWindowsService();

    /// <summary>Adds the Windows service lifetime under <see cref="ServiceName"/>; inactive outside a Windows service.</summary>
    /// <param name="services">The service collection</param>
    public static IServiceCollection AddRegistaWindowsService(this IServiceCollection services) =>
        services.AddWindowsService(options => options.ServiceName = ServiceName);
}
