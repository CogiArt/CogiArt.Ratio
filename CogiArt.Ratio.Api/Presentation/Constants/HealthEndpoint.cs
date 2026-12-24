// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Presentation.Constants;

/// <summary>
/// The anonymous health route for installers and Atrium: <see cref="Path"/>, outside <c>/api</c>, GET and HEAD only.
/// </summary>
public static class HealthEndpoint
{
    public const string Path = "/health";
    public const string ProxyCheckName = "proxy";
}
