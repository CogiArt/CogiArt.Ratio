// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using CogiArt.Common.Api.AppLink.Protocol;
using CogiArt.Common.Api.Hosting;

namespace CogiArt.Ratio.Api.Presentation.Hosting;

/// <summary>
/// The origin the owner's browser comes back to after a sign-in at the house. On this computer it is the first binding URL with a
/// loopback IP address, when it has a fixed port and the host filter accepts its host: the session cookie belongs to that one name, and
/// a browser on another name is led there before the sign-in starts. In the server mode there is none, the library takes the public
/// origin. Without one Ratio runs as before and pairing says that the address is missing.
/// </summary>
public static class RatioReturnOrigin
{
    public const string UrlsKey = "urls";
    public const string AllowedHostsKey = "AllowedHosts";
    private const string AnyHost = "*";
    private const char ListSeparator = ';';
    private const int DynamicPort = 0;

    /// <param name="configuration">The application configuration with the binding URLs and the accepted host names</param>
    /// <returns>The origin without a trailing slash, or null</returns>
    public static string? Of(IConfiguration configuration)
    {
        if (RatioHostingMode.Read(configuration) == KcHostingMode.Server)
        {
            return null;
        }

        var address = Entries(configuration[UrlsKey])
            .Select(url => Uri.TryCreate(url, UriKind.Absolute, out var uri) ? uri : null)
            .FirstOrDefault(IsLoopbackAddress);
        return address is null || address.Port == DynamicPort || !Accepts(Entries(configuration[AllowedHostsKey]), address.Host)
            ? null
            : AppLinkReturnOrigin.Normalize(address.GetLeftPart(UriPartial.Authority));
    }

    private static bool IsLoopbackAddress(Uri? uri) =>
        uri is not null && IPAddress.TryParse(uri.DnsSafeHost, out var address) && IPAddress.IsLoopback(address);

    private static bool Accepts(string[] hosts, string host) =>
        hosts.Any(entry => entry == AnyHost || string.Equals(entry, host, StringComparison.OrdinalIgnoreCase));

    private static string[] Entries(string? list) =>
        (list ?? string.Empty).Split(ListSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
}
