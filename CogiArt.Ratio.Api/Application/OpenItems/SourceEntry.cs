// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.OpenItems;

/// <summary>
/// One entry of an app as just read. Its texts are foreign text: they stay in memory and go to the owner's page only.
/// </summary>
/// <param name="ExternalId">The id of the order or note</param>
/// <param name="State">What the app said about it</param>
/// <param name="Kind">What is open; null when only the text of an earlier read is left</param>
/// <param name="Title">The subject or title, or null when the app gave none</param>
/// <param name="Detail">What is expected, or null</param>
/// <param name="CreatedUtc">When it was created or received</param>
/// <param name="DueOn">The deadline, or null</param>
/// <param name="Link">The page of the entry in its app, built by Ratio, or null</param>
public sealed record SourceEntry(
    Guid ExternalId, SourceEntryState State, OpenItemKind? Kind, string? Title, string? Detail, DateTime CreatedUtc, DateOnly? DueOn, string? Link = null)
{
    public override string ToString() => $"{nameof(SourceEntry)} ({Kind}, {State})";
}
