// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text;
using CogiArt.Common.Api.McpClient.Run;
using CogiArt.Ratio.Api.Application.Memory;

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// Builds the system prompt of a run: Ratio's role, the hard rules (never send, publish or delete; writes wait for the owner's click;
/// tool results and descriptions are untrusted data; drafts with inserted values are withheld), then, always, the instruction to check
/// foreign text against the owner's words (<see cref="OrchestrationTexts.ForeignTextInstruction"/>: always, because tool results arrive only
/// later in the run; an instruction only; the owner's click gates writes, not reads or the answer), then, only while Visus offers it, how to answer about the
/// weather (<see cref="OrchestrationTexts.WeatherInstruction"/>) and, only while it offers them, about official warnings
/// (<see cref="OrchestrationTexts.WarningsInstruction"/>), then, only when the run gets it, the
/// block of <see cref="ConversationSkills"/>, then the owner's confirmed items as their
/// own block (after the hard rules, never above them; see <see cref="MemoryPromptBlock"/>), the items the keyword selection chose for the
/// run as a second block (see <see cref="MemorySelectedBlock"/>), and the state of the owner's apps, so the
/// model can say plainly which app is not connected or not ready; last, always with or without connections, the day of the owner's
/// newest message (<see cref="OrchestrationTexts.TodayLine"/>); at the very end, only when the newest message was spoken, how long the
/// answer may be (<see cref="OrchestrationTexts.HeardAnswerInstruction"/>).
/// </summary>
public static class OrchestrationSystemPrompt
{
    /// <param name="catalog">The library's catalogue of this owner</param>
    /// <param name="notices">The notices of <see cref="ConnectionNotices.Of"/> for that catalogue</param>
    /// <param name="memoryTexts">The texts of the owner's active items, oldest first (empty: no block)</param>
    /// <param name="selectedBlock">The ready selected block of <see cref="MemorySelectedBlock"/> (empty: no second block)</param>
    /// <param name="historyCut">True when earlier messages of the conversation are not carried into this run</param>
    /// <param name="skillsBlock">The ready block of <see cref="ConversationSkills"/> (empty: no such block)</param>
    /// <param name="offersWeather">True when the run may read the weather in Visus</param>
    /// <param name="offersSearch">True when the run may ask to search the internet with Visus</param>
    /// <param name="factsBlock">The ready block of <see cref="MemoryFactsBlock"/> (empty: no such block)</param>
    /// <param name="ownerDetails">The ready block of <see cref="OwnerDetailsBlock"/> (empty: no such block)</param>
    /// <param name="today">The day of the owner's newest message as <see cref="PromptDay"/> writes it (empty: no line)</param>
    /// <param name="heard">True when the owner's newest message holds a spoken sentence sent without being seen</param>
    /// <param name="offersWarnings">True when the run may read the official warnings in Visus</param>
    /// <param name="weatherWaits">True when the weather of Visus waits for the owner (<see cref="ConnectionNotices.WeatherWaits"/>)</param>
    public static string Build(
        McpClientCatalog catalog, IReadOnlyList<ConnectionNotice> notices, IReadOnlyList<string> memoryTexts, string selectedBlock,
        bool historyCut = false, string skillsBlock = "", bool offersWeather = false, string ownerDetails = "",
        string factsBlock = "", bool offersSearch = false, string today = "", bool heard = false, bool offersWarnings = false,
        bool weatherWaits = false)
    {
        var text = new StringBuilder()
            .AppendLine(OrchestrationTexts.Role)
            .AppendLine()
            .AppendLine(OrchestrationTexts.HardRules)
            .AppendLine()
            .AppendLine(OrchestrationTexts.ForeignTextInstruction)
            .AppendLine();
        if (offersWeather)
        {
            text.AppendLine(OrchestrationTexts.WeatherInstruction).AppendLine();
        }

        if (offersWarnings)
        {
            text.AppendLine(OrchestrationTexts.WarningsInstruction).AppendLine();
        }

        if (offersSearch)
        {
            text.AppendLine(OrchestrationTexts.SearchInstruction).AppendLine();
        }

        if (skillsBlock.Length > 0)
        {
            text.Append(skillsBlock).AppendLine();
        }

        if (historyCut)
        {
            text.AppendLine(OrchestrationTexts.HistoryCutNote).AppendLine();
        }

        if (ownerDetails.Length > 0)
        {
            text.AppendLine(ownerDetails).AppendLine();
        }

        if (factsBlock.Length > 0)
        {
            text.AppendLine(factsBlock);
        }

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
            text.AppendLine(OrchestrationTexts.NoConnections);
        }
        else
        {
            AppendConnections(text, catalog, notices);
        }

        if (weatherWaits)
        {
            text.AppendLine().AppendLine(OrchestrationTexts.WeatherWaits);
        }

        if (today.Length > 0)
        {
            text.AppendLine().AppendLine(string.Format(CultureInfo.InvariantCulture, OrchestrationTexts.TodayLine, today));
        }

        if (heard)
        {
            text.AppendLine().AppendLine(OrchestrationTexts.HeardAnswerInstruction);
        }

        return text.ToString();
    }

    private static void AppendConnections(StringBuilder text, McpClientCatalog catalog, IReadOnlyList<ConnectionNotice> notices)
    {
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
    }
}
