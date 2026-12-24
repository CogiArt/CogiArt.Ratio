// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using CogiArt.Common.Api.Core.Outbound;

namespace CogiArt.Ratio.Api.Presentation.Hosting;

/// <summary>
/// The outbound address guard of CogiArt.Common on a server: a model or speech address the owner enters never reaches the server's own
/// network, except the entries of <c>Ratio:Hosting:AllowedPrivateEndpoints</c> (a local AI). Stricter than the library: an entry names
/// one host or address together with its port, so allowing a model server never opens another service of that machine, and a
/// link-local address (the metadata service of a hoster) can never be listed.
/// </summary>
public static class RatioOutboundGuard
{
    public const string EndpointsKey = "Ratio:Hosting:AllowedPrivateEndpoints";

    public const string EntryProblem =
        "Every entry of Ratio:Hosting:AllowedPrivateEndpoints must be a host name or an address with a port (127.0.0.1:11434), never a network or a link-local address.";

    /// <param name="guard">The guard options of CogiArt.Common, inside the AddCogiArtCommon callback</param>
    /// <param name="configuration">The application configuration</param>
    public static void Apply(KcOutboundAddressGuardOptions guard, IConfiguration configuration)
    {
        var entries = configuration.GetSection(EndpointsKey).GetChildren()
            .Select(child => child.Value?.Trim())
            .Where(value => !string.IsNullOrEmpty(value))
            .Select(value => value!)
            .ToList();
        if (!entries.TrueForAll(IsAllowable))
        {
            throw new InvalidOperationException(EntryProblem);
        }

        guard.Enabled = true;
        guard.AllowedPrivateEndpoints = entries;
    }

    private static bool IsAllowable(string entry) =>
        KcAllowedEndpoint.TryParse(entry, out var endpoint)
        && endpoint is { IsNetwork: false, Port: not null }
        && (endpoint.Network is not { } address || !IsLinkLocal(address.BaseAddress));

    private static bool IsLinkLocal(IPAddress address) =>
        KcAddressRanges.Restricted(address) == KcOutboundAddressCategory.LinkLocal;
}
