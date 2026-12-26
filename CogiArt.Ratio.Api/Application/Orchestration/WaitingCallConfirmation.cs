// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;
using System.Text.Json;
using CogiArt.Common.Api.Confirm;
using CogiArt.Common.Api.McpClient.Run;

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// A waiting tool call as the confirmation in Ratio's own window shows it: Ratio's fixed words first, then the app, the tool and all
/// stored arguments, never shortened, and the readable text last, so it cannot pass for the arguments. The version stands for the run, the call, the app, the tool and every argument.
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
        string?[] parts =
        [
            pending.Reads ? texts.Reads : texts.Writes,
            pending.EarlierCallMayHaveRun ? texts.EarlierCallMayHaveRun : null,
            pending.Reason == McpClientConfirmReason.ToolPolicy ? null : texts.ForeignContent,
            $"{texts.App}: {InvisibleText.Reveal(pending.ConnectionName)}\n{texts.Tool}: {InvisibleText.Reveal(tool)}",
            $"{texts.Arguments}:\n{pending.Arguments}",
            pending.Plain is null ? null : $"{texts.Text}:\n{pending.Plain.Text}",
        ];
        return new KcConfirmation(texts.Title, string.Join("\n\n", parts.Where(part => part is not null)), VersionOf(runId, pending));
    }

    private static string VersionOf(Guid runId, PendingConfirmationView pending) =>
        Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(
            new[] { runId.ToString(), pending.Id.ToString(), pending.ConnectionName, pending.ToolName, pending.Title, pending.Arguments })));
}
