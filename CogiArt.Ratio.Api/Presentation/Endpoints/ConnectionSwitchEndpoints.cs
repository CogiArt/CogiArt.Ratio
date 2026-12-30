// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Hosting;
using CogiArt.Common.Api.McpClient.Service;
using CogiArt.Common.Api.McpClient.Store;
using CogiArt.Common.Api.McpClient.Tools;
using CogiArt.Ratio.Api.Presentation.Constants;

namespace CogiArt.Ratio.Api.Presentation.Endpoints;

/// <summary>
/// The two writes of the connections a shared page may make: both only switch off, take no body and can be repeated. Switching on, the
/// name, the address, the token and deleting stay with the library's routes, which the shared page does not pass on.
/// </summary>
public static class ConnectionSwitchEndpoints
{
    public static IEndpointRouteBuilder MapRatioConnectionSwitches(this IEndpointRouteBuilder app)
    {
        RunEndpointConventions.Owner(app.MapPost(ConnectionSwitchRoutes.ConnectionOff, ConnectionOffAsync).WithWriteKind(KcWriteKind.Ordinary));
        RunEndpointConventions.Owner(app.MapPost(ConnectionSwitchRoutes.ToolOff, ToolOffAsync).WithWriteKind(KcWriteKind.Ordinary));
        return app;
    }

    private static async Task<IResult> ConnectionOffAsync(
        Guid connectionId, McpClientConnectionService connections, CancellationToken cancellationToken)
    {
        if ((await connections.ListAsync(cancellationToken)).FirstOrDefault(one => one.Id == connectionId) is not { } connection)
        {
            return Results.NotFound();
        }

        if (!connection.Enabled)
        {
            return Results.NoContent();
        }

        var result = await connections.UpdateAsync(connectionId, connection.Name, enabled: false);
        return result.Outcome == McpClientConnectionOutcome.Saved ? Results.NoContent() : Results.NotFound();
    }

    private static async Task<IResult> ToolOffAsync(Guid toolId, McpClientToolService tools) =>
        await tools.SetPolicyAsync(toolId, McpClientToolPolicy.Off, null) == McpClientPolicyOutcome.Saved
            ? Results.NoContent()
            : Results.NotFound();
}
