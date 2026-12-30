// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Auth.Endpoints;
using CogiArt.Common.Api.Hosting;
using CogiArt.Common.Api.McpClient.Endpoints;
using CogiArt.Common.Api.McpClient.Service;
using CogiArt.Ratio.Api.Presentation.Endpoints;

namespace CogiArt.Ratio.Api.Presentation.Security;

/// <summary>
/// A connection that is switched off is left alone by everything but Ratio's own page: its check and its tool refresh, both of which call
/// the other app, are refused for a shared page as a step of the own page. Every other route of the library passes as it is.
/// </summary>
public static class FramedCheckGuard
{
    private const string ConnectionIdKey = "connectionId";

    /// <param name="builder">A route of the library's connections</param>
    /// <param name="kind">The library's kind of the route</param>
    public static void Attach(RouteHandlerBuilder builder, KcAuthEndpointKind kind)
    {
        if (kind == KcAuthEndpointKind.OwnerWrite)
        {
            builder.AddEndpointFilter(async (context, next) =>
                await RefusesAsync(context.HttpContext) ? RunEndpointConventions.OwnPage(context.HttpContext) : await next(context));
        }
    }

    private static async Task<bool> RefusesAsync(HttpContext http)
    {
        if (http.GetEndpoint() is not RouteEndpoint { RoutePattern.RawText: McpClientRoutes.Test or McpClientRoutes.Refresh }
            || !KcOwnPage.IsElsewhere(http)
            || !Guid.TryParse(http.Request.RouteValues[ConnectionIdKey]?.ToString(), out var connectionId))
        {
            return false;
        }

        var connections = http.RequestServices.GetRequiredService<McpClientConnectionService>();
        return (await connections.ListAsync(http.RequestAborted)).Any(one => one.Id == connectionId && !one.Enabled);
    }
}
