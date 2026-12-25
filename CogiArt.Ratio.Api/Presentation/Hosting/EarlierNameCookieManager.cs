// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.AspNetCore.Authentication.Cookies;

namespace CogiArt.Ratio.Api.Presentation.Hosting;

/// <summary>
/// Reads the session cookie under its present name and, only when there is none, under the earlier one; writes and deletes the present
/// one alone.
/// </summary>
/// <param name="earlierName">The full earlier name for the hosting mode</param>
public sealed class EarlierNameCookieManager(string earlierName) : ICookieManager
{
    private readonly ChunkingCookieManager _cookies = new();

    public string? GetRequestCookie(HttpContext context, string key) =>
        _cookies.GetRequestCookie(context, key) ?? _cookies.GetRequestCookie(context, earlierName);

    public void AppendResponseCookie(HttpContext context, string key, string? value, CookieOptions options) =>
        _cookies.AppendResponseCookie(context, key, value, options);

    public void DeleteCookie(HttpContext context, string key, CookieOptions options) => _cookies.DeleteCookie(context, key, options);
}
