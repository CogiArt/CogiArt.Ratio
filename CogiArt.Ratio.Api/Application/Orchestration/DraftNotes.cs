// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.McpClient.Service;
using CogiArt.Ratio.Api.Domain.Constants;

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// The notes about drafts and read notes as a view may show them now, so the owner sees where the link leads: a note keeps its address only while
/// its connection is still stored, made by a setup, accepted as Dictor and at the same address, else a question back stays one without an address and a draft
/// becomes the sentence to look in Dictor (<see cref="DraftNoteKind.LookInDictor"/>; equal notes are one). A note without an address always stays.
/// </summary>
public static class DraftNotes
{
    /// <param name="notes">The notes of the run</param>
    /// <param name="connections">The owner's stored connections as they are now</param>
    public static IReadOnlyList<DraftNoteView> Current(
        IReadOnlyList<DraftNoteView> notes, IReadOnlyList<McpClientConnectionSummary> connections) =>
        notes.Select(note => note.Target is not { } target || Holds(target, connections) ? note : WithoutAddress(note))
            .Distinct()
            .ToList();

    /// <summary>A read note has nothing to say without its address, so one whose connection no longer holds is gone.</summary>
    /// <param name="notes">The read notes of the run</param>
    /// <param name="connections">The owner's stored connections as they are now</param>
    public static IReadOnlyList<ReadNoteView> Current(
        IReadOnlyList<ReadNoteView> notes, IReadOnlyList<McpClientConnectionSummary> connections) =>
        notes.Where(note => note.Target is not { } target || Holds(target, connections)).ToList();

    private static DraftNoteView WithoutAddress(DraftNoteView note) =>
        new(note.Kind == DraftNoteKind.AskedBack ? DraftNoteKind.AskedBack : DraftNoteKind.LookInDictor, null);

    private static bool Holds(AppTarget target, IReadOnlyList<McpClientConnectionSummary> connections) =>
        KnownAppConnections.From(connections).MadeOwn(target.ConnectionId) && connections.Any(connection => connection.Id == target.ConnectionId
            && !connection.ServerChanged
            && string.Equals(connection.AcceptedServerName, target.ServerName, StringComparison.Ordinal)
            && string.Equals(connection.BaseUrl, target.Address, StringComparison.Ordinal));
}
