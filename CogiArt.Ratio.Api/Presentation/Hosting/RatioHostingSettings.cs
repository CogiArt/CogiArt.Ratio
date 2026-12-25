// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Hosting;
using CogiArt.Ratio.Api.Infrastructure.Security;
using CogiArt.Ratio.Api.Infrastructure.Storage;

namespace CogiArt.Ratio.Api.Presentation.Hosting;

/// <summary>
/// Ratio's settings of the hosting area of CogiArt.Common, and what follows from the mode in the Auth area and the outbound guard. The session cookie, also under its earlier name (<see cref="EarlierSessionCookie"/>), is the only cookie the Origin rule counts as a sign-in.
/// The local mode (default) serves this computer only. The server mode (<c>Ratio:Hosting:Mode=Server</c>) names the public https origin,
/// the key ring folder and the data folder, which the library checks before the start; it refuses every unsafe combination. There the
/// first setup asks for a one-time code out of a file, the library demands the authenticator app, and outgoing model addresses into the
/// server's own network are refused.
/// There alone the administrator may name apps of the same server (<see cref="SameMachineHostsKey"/>): the McpClient area then calls
/// them over https, and every connect demands that the name resolves to loopback. Without an entry, and always in the local mode, Ratio
/// calls no https host. The address a browser comes back to from the house follows from the mode too (<see cref="RatioReturnOrigin"/>).
/// In both modes <see cref="FrameOriginsKey"/> names the origins of a page that shows Ratio together with other apps; none by default.
/// </summary>
public static class RatioHostingSettings
{
    public const string DataRootPathName = "data";
    public const string SameMachineHostsKey = "Ratio:Hosting:SameMachineHosts";
    public const string FrameOriginsKey = "Ratio:Hosting:FrameOrigins";
    private const string SetupCodeFileName = "setup-code";

    /// <param name="options">The options of CogiArt.Common, inside the AddCogiArtCommon callback</param>
    /// <param name="configuration">The application configuration</param>
    public static void Apply(CogiArtCommonOptions options, IConfiguration configuration)
    {
        var hosting = options.Hosting;
        hosting.Mode = RatioHostingMode.Read(configuration);
        hosting.OriginRuleCookieNames = [options.Auth.CookieName, EarlierSessionCookie.Name];
        hosting.FrameOrigins = Entries(configuration, FrameOriginsKey);
        options.AppLink.ReturnOrigin = RatioReturnOrigin.Of(configuration);
        if (!hosting.IsServer)
        {
            return;
        }

        hosting.PublicOrigin = configuration[RatioHostingMode.PublicOriginKey];
        hosting.KeyRingPath = DataProtectionSetup.ResolveKeyRingPath(configuration);
        hosting.DataPaths[DataRootPathName] = RatioDataRoot.Resolve(configuration[RatioDataRoot.Key]);
        options.Auth.SetupCodeFile = RatioDataRoot.PathOf(configuration, RatioHostingMode.SetupCodeFileKey, SetupCodeFileName);
        RatioOutboundGuard.Apply(options.OutboundAddressGuard, configuration);
        options.McpClient.AllowedHttpsHosts = Entries(configuration, SameMachineHostsKey);
        options.McpClient.HttpsHostsOnThisMachine = true;
    }

    private static List<string> Entries(IConfiguration configuration, string key) =>
        configuration.GetSection(key).GetChildren()
            .Select(child => child.Value?.Trim())
            .Where(value => !string.IsNullOrEmpty(value))
            .Select(value => value!)
            .ToList();
}
