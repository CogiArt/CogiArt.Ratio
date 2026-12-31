// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Domain.Constants;

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// An app's web address (Dictor, Auditus) derived from the MCP address the owner stored for the connection: its origin, and only when that address is an
/// http or https URL with exactly the library's MCP route (<see cref="DictorWeb.McpPath"/>) and without user, query or fragment. Any other
/// address has no web base.
/// </summary>
public static class AppWebBase
{
    /// <param name="mcpAddress">The stored address of the connection</param>
    public static string? Of(string mcpAddress) =>
        Uri.TryCreate(mcpAddress, UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
        && uri.UserInfo.Length == 0
        && uri.Query.Length == 0
        && uri.Fragment.Length == 0
        && string.Equals(uri.AbsolutePath, DictorWeb.McpPath, StringComparison.Ordinal)
            ? uri.GetLeftPart(UriPartial.Authority)
            : null;
}
