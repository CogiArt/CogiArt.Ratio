// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.McpClient.Run;
using CogiArt.Common.Api.McpClient.Store;
using CogiArt.Common.Api.McpClient.Tools;

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// Reads from the stored state which tools of a connection wait for the owner: new ones, and changed ones the owner had not switched
/// off. Asks no other app.
/// </summary>
/// <param name="tools">The library's tools of the owner's connections</param>
public sealed class WaitingToolReader(McpClientToolService tools)
{
    /// <param name="catalog">The library's catalogue of this owner</param>
    /// <param name="cancellationToken">The request's cancellation</param>
    public async Task<IReadOnlyDictionary<Guid, IReadOnlyList<WaitingTool>>> ReadAsync(
        McpClientCatalog catalog, CancellationToken cancellationToken)
    {
        var waiting = new Dictionary<Guid, IReadOnlyList<WaitingTool>>();
        foreach (var connection in catalog.Connections.Where(one => one.Enabled && one.PendingReviewTools > 0))
        {
            var rows = await tools.ToolsAsync(connection.ConnectionId, cancellationToken) ?? [];
            waiting[connection.ConnectionId] = rows
                .Where(tool => tool.State == McpClientToolState.New
                    || (tool.State == McpClientToolState.Changed && tool.Policy != McpClientToolPolicy.Off))
                .Select(tool => new WaitingTool(tool.Name, string.IsNullOrWhiteSpace(tool.Title) ? tool.Name : tool.Title))
                .ToList();
        }

        return waiting;
    }
}
