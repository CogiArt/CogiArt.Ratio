// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using CogiArt.Common.Api.McpClient.Run;

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// A tool call that waits for the owner's click, as the confirmation card shows it. The arguments are the library's stored arguments
/// of exactly this call (pretty JSON), never text the model wrote about it.
/// </summary>
/// <param name="Id">The waiting call's id (the library's pending id)</param>
/// <param name="ConnectionName">The connection (app) it goes to</param>
/// <param name="ToolName">The tool's name in that app</param>
/// <param name="Title">The tool's accepted title, if any</param>
/// <param name="Arguments">The stored arguments as indented JSON, complete (the library caps their size); invisible format characters
/// are shown as their \u escape</param>
/// <param name="Plain">The same arguments for the plain card, or null when the card shows only <paramref name="Arguments"/></param>
/// <param name="ExpiresUtc">Until when the call can be confirmed</param>
/// <param name="EarlierCallMayHaveRun">True when an earlier call of the same tool in this run ended with an unknown outcome, so the card
/// warns the owner to check in the app before allowing another</param>
/// <param name="Sources">What had been read or pasted in the conversation when the call was asked for, or null</param>
/// <param name="Reads">True for a tool that only reads</param>
/// <param name="Reason">Why the library asks: the tool's policy, or foreign content in a run whose connection can pass things on</param>
/// <param name="AllowedInFrame">True only for the search of a Visus connection a setup made, with its words in the plain card: the owner's
/// yes is then also taken from a page that shows several apps</param>
public sealed record PendingConfirmationView(
    Guid Id, string ConnectionName, string ToolName, string? Title, string Arguments, DateTime ExpiresUtc, bool EarlierCallMayHaveRun = false, ConfirmationPlain? Plain = null,
    CardSources? Sources = null,
    [property: JsonConverter(typeof(JsonStringEnumConverter<McpClientConfirmReason>))] McpClientConfirmReason Reason = McpClientConfirmReason.ToolPolicy,
    bool Reads = false, bool AllowedInFrame = false)
{
    private static readonly JsonSerializerOptions Readable = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, WriteIndented = true };

    /// <summary>The card of the library's waiting call: its stored arguments, indented, with invisible format characters escaped.</summary>
    /// <param name="pending">The library's waiting call</param>
    public static PendingConfirmationView Of(McpClientPendingCall pending) =>
        new(pending.Id, pending.ConnectionName, pending.ToolName, pending.Title, InvisibleText.Reveal(pending.Arguments.ToJsonString(Readable)), pending.ExpiresUtc, Reason: pending.Reason);
}
