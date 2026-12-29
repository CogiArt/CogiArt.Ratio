// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json.Nodes;
using CogiArt.Common.Api.McpClient.Run;
using CogiArt.Ratio.Api.Domain.Constants;

namespace CogiArt.Ratio.Api.Application.OpenItems;

/// <summary>
/// Reads Auditus' notes for "Still open": a list, or one note by its id. Done and stepped back (answered, read or removed in the mail
/// program) are both an end Auditus stated itself; any other state is unclear.
/// </summary>
internal static class AuditusNotes
{
    private const string DayFormat = "yyyy-MM-dd";

    /// <param name="result">The end of the call of <c>list_notes</c></param>
    /// <param name="asked">How many notes were asked for</param>
    /// <returns>The entries and whether there are more, or null when the answer cannot be read as a whole</returns>
    internal static (IReadOnlyList<SourceEntry> Entries, bool HasMore)? ReadList(McpClientCallResult result, int asked)
    {
        if (UntrustedAnswer.DataOf(result) is not JsonObject list || list[AuditusNoteProtocol.ItemsKey] is not JsonArray items)
        {
            return null;
        }

        return UntrustedAnswer.Whole(items.Select(Entry), asked) is { } entries
            ? (entries, !UntrustedAnswer.IsFalse(list[AuditusNoteProtocol.TruncatedKey]))
            : null;
    }

    /// <param name="result">The end of the call of <c>get_note</c></param>
    /// <param name="asked">The id that was asked for; another note is no answer</param>
    internal static SourceEntry? ReadOne(McpClientCallResult result, Guid asked) =>
        Entry(UntrustedAnswer.DataOf(result)) is { } entry && entry.ExternalId == asked ? entry : null;

    /// <param name="day">A day of the calendar</param>
    internal static string Day(DateOnly day) => day.ToString(DayFormat, CultureInfo.InvariantCulture);

    private static SourceEntry? Entry(JsonNode? node)
    {
        if (node is not JsonObject note
            || UntrustedAnswer.Id(note[AuditusNoteProtocol.IdKey]) is not { } id
            || UntrustedAnswer.Text(note[AuditusNoteProtocol.StateKey]) is not { } state
            || !DateTime.TryParse(
                UntrustedAnswer.Text(note[AuditusNoteProtocol.ReceivedUtcKey]), CultureInfo.InvariantCulture,
                DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var received))
        {
            return null;
        }

        DateOnly? due = DateOnly.TryParseExact(
            UntrustedAnswer.Text(note[AuditusNoteProtocol.DeadlineKey]), DayFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)
            ? day
            : null;
        return new SourceEntry(
            id,
            state switch
            {
                AuditusNoteProtocol.StateOpen => SourceEntryState.Open,
                AuditusNoteProtocol.StateDone or AuditusNoteProtocol.StateSteppedBack => SourceEntryState.Ended,
                _ => SourceEntryState.Unclear,
            },
            OpenItemKind.Message,
            UntrustedAnswer.Line(note[AuditusNoteProtocol.TopicKey]) ?? UntrustedAnswer.Line(note[AuditusNoteProtocol.SubjectKey]),
            UntrustedAnswer.Line(note[AuditusNoteProtocol.ExpectedActionKey]),
            received,
            due);
    }
}
