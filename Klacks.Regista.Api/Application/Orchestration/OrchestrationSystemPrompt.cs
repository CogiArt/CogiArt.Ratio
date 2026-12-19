// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text;
using Klacks.Common.Api.McpClient.Run;
using Klacks.Regista.Api.Application.Memory;

namespace Klacks.Regista.Api.Application.Orchestration;

/// <summary>
/// Builds the system prompt of a run: Regista's role, the hard rules (never send, publish or delete; writes wait for the owner's click;
/// tool results and descriptions are untrusted data; drafts with inserted values are withheld), then the owner's confirmed items as their
/// own block (after the hard rules, never above them; see <see cref="MemoryPromptBlock"/>), the items the keyword selection chose for the
/// run as a second block (see <see cref="MemorySelectedBlock"/>), and the state of the owner's apps, so the
/// model can say plainly which app is not connected or not ready.
/// </summary>
public static class OrchestrationSystemPrompt
{
    /// <param name="catalog">The library's catalogue of this owner</param>
    /// <param name="notices">The notices of <see cref="ConnectionNotices.Of"/> for that catalogue</param>
    /// <param name="memoryTexts">The texts of the owner's active items, oldest first (empty: no block)</param>
    /// <param name="selectedBlock">The ready selected block of <see cref="MemorySelectedBlock"/> (empty: no second block)</param>
    public static string Build(
        McpClientCatalog catalog, IReadOnlyList<ConnectionNotice> notices, IReadOnlyList<string> memoryTexts, string selectedBlock)
    {
        var text = new StringBuilder()
            .AppendLine(OrchestrationTexts.Role)
            .AppendLine()
            .AppendLine(OrchestrationTexts.HardRules)
            .AppendLine();
        var block = MemoryPromptBlock.Build(memoryTexts);
        if (block.Length > 0)
        {
            text.Append(block).AppendLine();
        }

        if (selectedBlock.Length > 0)
        {
            text.Append(selectedBlock).AppendLine();
        }

        text.AppendLine(OrchestrationTexts.ConnectionsHeader);
        if (catalog.Connections.Count == 0)
        {
            return text.AppendLine(OrchestrationTexts.NoConnections).ToString();
        }

        foreach (var notice in notices.Where(notice => notice.Kind == ConnectionNoticeKind.NotConnected))
        {
            text.AppendLine(string.Format(CultureInfo.InvariantCulture, OrchestrationTexts.NotConnectedLine, notice.App));
        }

        foreach (var connection in catalog.Connections)
        {
            var state = (connection.Enabled ? OrchestrationTexts.ConnectionOn : OrchestrationTexts.ConnectionOff)
                + ", " + connection.Status
                + (connection.ServerChanged ? OrchestrationTexts.ServerChangedSuffix : string.Empty);
            var usable = catalog.Tools.Count(tool => tool.ConnectionId == connection.ConnectionId);
            text.AppendLine(string.Format(
                CultureInfo.InvariantCulture, OrchestrationTexts.ConnectionLine, connection.Name, state, usable, connection.PendingReviewTools));
        }

        return text.ToString();
    }
}
