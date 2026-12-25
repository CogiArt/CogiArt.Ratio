// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Hosting;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.Extensions.Options;

namespace CogiArt.Ratio.Api.Presentation.Hosting;

/// <summary>
/// Keeps a device signed in that still holds the session cookie under its earlier name: the session is read from it, checked like any
/// other, and the next read answers with the same session under the present name and the same end. The earlier cookie itself is left
/// alone, because another app on this computer may use that name; it ends with the session.
/// </summary>
public static class EarlierSessionCookie
{
    public const string Name = KcAuthOptions.DefaultCookieName;

    /// <param name="services">The app's services, after the library's</param>
    public static IServiceCollection AddEarlierSessionCookie(this IServiceCollection services)
    {
        services.AddOptions<CookieAuthenticationOptions>(KcAuthOptions.DefaultSchemeName)
            .Configure<IOptions<CogiArtCommonOptions>>((cookie, common) =>
                cookie.CookieManager = new EarlierNameCookieManager(KcHostingCookies.Name(Name, common.Value.Hosting.Mode)));
        return services;
    }

    /// <param name="app">The pipeline, after the authentication</param>
    public static IApplicationBuilder UseEarlierSessionCookie(this IApplicationBuilder app) => app.Use(async (context, next) =>
    {
        if (HttpMethods.IsGet(context.Request.Method))
        {
            await RenameAsync(context);
        }

        await next(context);
    });

    private static async Task RenameAsync(HttpContext context)
    {
        var common = context.RequestServices.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value;
        var mode = common.Hosting.Mode;
        var present = KcHostingCookies.Name(common.Auth.CookieName, mode);
        if (context.Request.Cookies.ContainsKey(present)
            || context.Request.Cookies[KcHostingCookies.Name(Name, mode)] is not { } value
            || await context.AuthenticateAsync(common.Auth.SchemeName) is not { Succeeded: true, Properties: { } session })
        {
            return;
        }

        var cookie = KcHostingCookies.Options(mode);
        cookie.Expires = session.ExpiresUtc;
        context.Response.Cookies.Append(present, value, cookie);
    }
}
