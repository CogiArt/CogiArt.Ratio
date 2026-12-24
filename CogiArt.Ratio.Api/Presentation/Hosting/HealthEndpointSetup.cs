// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Presentation.Constants;

using CogiArt.Common.Api.Hosting;

namespace CogiArt.Ratio.Api.Presentation.Hosting;

/// <summary>
/// The anonymous health route <see cref="HealthEndpoint.Path"/> (GET and HEAD) for the Windows installer and Atrium: 200 with the body
/// <c>Healthy</c> when the registered checks pass (the database check, <c>DatabaseHealthSetup</c>: at most 5 seconds, its answer reused
/// for 2 seconds), otherwise 503 with <c>Unhealthy</c>; never cached, never more than that word. It needs no session and no request header
/// (a read outside <c>/api</c>), and sits behind the library's host filter and the security headers like every route; a write to the
/// path is not mapped.
/// </summary>
public static class HealthEndpointSetup
{
    private static readonly string[] Methods = [HttpMethods.Get, HttpMethods.Head];

    /// <summary>On a server the health route also says whether the proxy's forwarded headers are taken.</summary>
    /// <param name="services">The service collection that receives the health check</param>
    /// <param name="isServer">True in the server mode</param>
    public static IServiceCollection AddRatioProxyHealth(this IServiceCollection services, bool isServer)
    {
        if (isServer)
        {
            services.AddHealthChecks().AddCheck<KcForwardedHeadersHealthCheck>(HealthEndpoint.ProxyCheckName);
        }

        return services;
    }

    /// <param name="endpoints">The route builder that receives the health route</param>
    public static IEndpointConventionBuilder MapRatioHealth(this IEndpointRouteBuilder endpoints) =>
        endpoints.MapHealthChecks(HealthEndpoint.Path)
            .WithMetadata(new HttpMethodMetadata(Methods))
            .AllowAnonymous();
}
