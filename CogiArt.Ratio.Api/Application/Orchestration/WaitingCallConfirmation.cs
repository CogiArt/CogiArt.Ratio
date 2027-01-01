// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using CogiArt.Common.Api.Confirm;
using CogiArt.Common.Api.McpClient.Run;

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// A waiting tool call as the confirmation in Ratio's own window shows it: Ratio's fixed words first, then the app and the readable text.
/// The tool and all stored arguments, never shortened, are the details, a field of their own no readable text can pass for; they are open
/// from the start where there is no readable text. The version stands for the run, the call, the app, the tool and every argument.
/// </summary>
public static class WaitingCallConfirmation
{
    /// <param name="runId">The run that waits</param>
    /// <param name="pending">The waiting call</param>
    /// <param name="language">The UI language of the owner, or null</param>
    public static KcConfirmation Of(Guid runId, PendingConfirmationView pending, string? language)
    {
        var texts = WaitingCallTexts.Of(language);
        var tool = pending.Title is null ? pending.ToolName : $"{pending.Title} ({pending.ToolName})";
        var search = pending.Plain?.Template == ConfirmationTemplate.VisusSearch;
        var warnings = pending.Plain?.Template == ConfirmationTemplate.VisusWarnings;
        string?[] parts =
        [
            search ? texts.SearchSends : warnings ? texts.WarningsShown : pending.Reads ? texts.Reads : texts.Writes,
            warnings ? texts.WarningsHint : null,
            search ? texts.WrittenByRatio : null,
            search ? SourcesOf(pending.Sources, texts) : null,
            pending.EarlierCallMayHaveRun ? search ? texts.EarlierSearch : texts.EarlierCallMayHaveRun : null,
            pending.Reason == McpClientConfirmReason.ToolPolicy || warnings ? null : texts.ForeignContent,
            $"{texts.App}: {InvisibleText.Reveal(pending.ConnectionName)}",
            pending.Plain is null || warnings ? null : $"{texts.Text}:\n{pending.Plain.Text}",
        ];
        return new KcConfirmation(
            search ? texts.SearchTitle : warnings ? texts.WarningsTitle : texts.Title,
            string.Join("\n\n", parts.Where(part => part is not null)),
            VersionOf(runId, pending),
            $"{texts.Tool}: {InvisibleText.Reveal(tool)}\n\n{texts.Arguments}:\n{pending.Arguments}",
            DetailsOpen: pending.Plain is null);
    }

    private static string? SourcesOf(CardSources? sources, WaitingCallTexts texts)
    {
        if (sources is null)
        {
            return null;
        }

        var named = sources.Connections
            .Select(source => source.Date is null
                ? InvisibleText.Reveal(source.Connection)
                : string.Format(CultureInfo.InvariantCulture, texts.SourceDated, InvisibleText.Reveal(source.Connection), DateOf(source.Date, texts)))
            .Concat(sources.PastedText ? [texts.SourcePasted] : [])
            .Concat(sources.RememberedPastedText ? [texts.SourceRemembered] : [])
            .ToList();
        return named.Count == 0 ? null : string.Format(CultureInfo.InvariantCulture, texts.Sources, string.Join(", ", named));
    }

    private static string DateOf(string stored, WaitingCallTexts texts)
    {
        var culture = CultureInfo.GetCultureInfo(texts.Culture);
        if (DateOnly.TryParseExact(stored, ResultDate.DayFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var day))
        {
            return day.ToString(texts.DayFormat, culture);
        }

        return DateTimeOffset.TryParse(stored, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var instant)
            ? instant.ToLocalTime().ToString(texts.DayFormat, culture)
            : stored;
    }

    private static string VersionOf(Guid runId, PendingConfirmationView pending) =>
        Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(
            new[] { runId.ToString(), pending.Id.ToString(), pending.ConnectionName, pending.ToolName, pending.Title, pending.Arguments })));
}
