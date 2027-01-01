// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Llm.Providers;
using CogiArt.Common.Api.McpClient;
using CogiArt.Common.Api.McpClient.Run;
using CogiArt.Common.Api.McpClient.Service;
using CogiArt.Ratio.Api.Domain.Constants;

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// Reads what is missing before a request, from the stored state of the connections (no other app and no model is called): the same
/// notices a run would show (<see cref="ConnectionNotices"/>).
/// </summary>
/// <param name="mcp">The library's McpClient area of the current owner</param>
/// <param name="connections">The library's connection list</param>
/// <param name="llms">The library's model resolution</param>
/// <param name="waitingTools">Names the tools that wait for the owner</param>
public sealed class ReadinessReader(IKcMcpClientService mcp, McpClientConnectionService connections, ILlmProviderFactory llms, WaitingToolReader waitingTools)
{
    /// <param name="cancellationToken">The request's cancellation</param>
    public async Task<ReadinessView> ReadAsync(CancellationToken cancellationToken)
    {
        var catalog = await mcp.GetCatalogAsync(McpClientCatalogMode.Stored, cancellationToken);
        var apps = KnownAppConnections.From(await connections.ListAsync(cancellationToken));
        var notices = ConnectionNotices.Of(catalog, apps, await waitingTools.ReadAsync(catalog, cancellationToken)).ToList();
        if (await llms.ResolveForTaskAsync(RatioLlmTaskKeys.Orchestration, cancellationToken) is null)
        {
            notices.Add(new ConnectionNotice(ConnectionNoticeKind.NoModel, string.Empty));
        }

        return new ReadinessView(notices);
    }
}
