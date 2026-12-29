// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json.Nodes;
using CogiArt.Common.Api.McpClient.Run;
using CogiArt.Ratio.Api.Domain.Constants;

namespace CogiArt.Ratio.Api.Application.OpenItems;


/// <summary>
/// Reads Dictor's list of orders for "Still open". Open: the latest draft waits for the release, or Dictor waits for an answer. Ended: the order or its
/// latest draft is released, or that draft is discarded and Dictor waits for nothing. Anything else is unclear and changes nothing. An
/// order whose draft holds values the owner filled in comes without its subject (Dictor leaves it out).
/// </summary>
internal static class DictorOrders
{
    /// <param name="result">The end of the call of <c>list_drafts</c></param>
    /// <param name="webBase">Dictor's web address, or null when it is not known</param>
    /// <returns>The entries, or null when the answer cannot be read as a whole</returns>
    internal static IReadOnlyList<SourceEntry>? Read(McpClientCallResult result, string? webBase)
    {
        if (UntrustedAnswer.DataOf(result) is not JsonArray orders)
        {
            return null;
        }

        var entries = orders.Select(order => Entry(order as JsonObject, webBase)).ToList();
        return entries.Contains(null) ? null : entries.OfType<SourceEntry>().ToList();
    }

    private static SourceEntry? Entry(JsonObject? order, string? webBase)
    {
        if (order is null
            || UntrustedAnswer.Id(order[DictorJobProtocol.OrderIdKey]) is not { } id
            || UntrustedAnswer.Text(order[DictorOrderStates.StateKey]) is not { } state
            || !DateTime.TryParse(
                UntrustedAnswer.Text(order[DictorListProtocol.CreatedUtcKey]), CultureInfo.InvariantCulture,
                DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var created))
        {
            return null;
        }

        var asks = state == DictorOrderStates.OrderAwaitingAnswer;
        return new SourceEntry(
            id,
            StateOf(state, asks, UntrustedAnswer.Text((order[DictorListProtocol.LatestDraftKey] as JsonObject)?[DictorOrderStates.StateKey])),
            asks ? OpenItemKind.QuestionWaiting : OpenItemKind.DraftWaiting,
            UntrustedAnswer.Line(order[DictorOrderStates.SubjectKey]),
            null,
            created,
            null,
            webBase is null ? null : webBase + DictorWeb.OrderPath + id.ToString(DictorJobProtocol.OrderIdFormat));
    }

    private static SourceEntryState StateOf(string order, bool asks, string? draft)
    {
        if (order == DictorOrderStates.OrderReleased)
        {
            return SourceEntryState.Ended;
        }

        if (asks)
        {
            return SourceEntryState.Open;
        }

        return draft switch
        {
            DictorOrderStates.DraftAwaitingRelease => SourceEntryState.Open,
            DictorOrderStates.DraftReleased or DictorOrderStates.DraftDiscarded => SourceEntryState.Ended,
            _ => SourceEntryState.Unclear,
        };
    }
}
