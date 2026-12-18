// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Regista.Api.Presentation.Constants;
using Microsoft.Extensions.Primitives;

namespace Klacks.Regista.Api.Presentation.Middleware;

/// <summary>
/// Keeps web pages in the owner's browser from changing data through the local API, on top of the library's Origin rule and the
/// SameSite cookie: every request that is not GET, HEAD or OPTIONS needs the custom header <c>X-Regista-Request: 1</c> (a browser sends a
/// preflight for it, and the API answers no CORS headers), and a request the browser marks as cross-site is refused. Refused requests
/// get 403 with an empty body. Only a GET or HEAD outside <c>/api</c> (a UI page or file; <c>//api/x</c> counts as below <c>/api</c>) is
/// not checked: the UI must load on a top-level navigation from another site. Regista runs no MCP server, so there is no exception.
/// </summary>
/// <param name="next">The next step of the request pipeline</param>
public sealed class RequestGuardMiddleware(RequestDelegate next)
{
    public Task InvokeAsync(HttpContext context)
    {
        if (IsUiRead(context.Request))
        {
            return next(context);
        }

        if (IsCrossSite(context.Request))
        {
            return Refuse(context);
        }

        if (!IsReadOnly(context.Request) && !HasRequiredHeader(context.Request))
        {
            return Refuse(context);
        }

        return next(context);
    }

    private static Task Refuse(HttpContext context)
    {
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        return Task.CompletedTask;
    }

    private static bool IsUiRead(HttpRequest request) =>
        (HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method))
        && !ApiPaths.IsApiPath(request.Path);

    private static bool IsReadOnly(HttpRequest request) =>
        HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method) || HttpMethods.IsOptions(request.Method);

    private static bool HasRequiredHeader(HttpRequest request) =>
        request.Headers.TryGetValue(RequestGuardHeaders.RequiredHeaderName, out var values)
        && values.Count == 1
        && string.Equals(values[0], RequestGuardHeaders.RequiredHeaderValue, StringComparison.Ordinal);

    private static bool IsCrossSite(HttpRequest request) =>
        request.Headers.TryGetValue(RequestGuardHeaders.FetchSiteHeaderName, out StringValues values)
        && values.Any(value => string.Equals(value?.Trim(), RequestGuardHeaders.CrossSiteValue, StringComparison.OrdinalIgnoreCase));
}
