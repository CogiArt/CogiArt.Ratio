// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Hosting;

namespace CogiArt.Ratio.Api.Presentation.Hosting;

/// <summary>
/// Reads how this installation is reached from <c>Ratio:Hosting:Mode</c>: <c>Local</c> (also when unset) for the owner's own
/// computer, <c>Server</c> for a Linux server behind a reverse proxy. Any other value stops the start, so a typo can never leave a
/// server in the local mode.
/// </summary>
public static class RatioHostingMode
{
    public const string ModeKey = "Ratio:Hosting:Mode";
    public const string PublicOriginKey = "Ratio:Hosting:PublicOrigin";
    public const string SetupCodeFileKey = "Ratio:Hosting:SetupCodeFile";
    public const string UnknownModeProblem = "Ratio:Hosting:Mode must be Local or Server.";

    /// <param name="configuration">The application configuration</param>
    public static KcHostingMode Read(IConfiguration configuration)
    {
        var value = configuration[ModeKey]?.Trim();
        if (string.IsNullOrEmpty(value) || string.Equals(value, nameof(KcHostingMode.Local), StringComparison.OrdinalIgnoreCase))
        {
            return KcHostingMode.Local;
        }

        return string.Equals(value, nameof(KcHostingMode.Server), StringComparison.OrdinalIgnoreCase)
            ? KcHostingMode.Server
            : throw new InvalidOperationException(UnknownModeProblem);
    }
}
