// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Domain.Constants;

/// <summary>
/// Auditus' notes as its reading MCP tools take and answer them (read from <c>CogiArt.Auditus.Api/Application/Assistant</c> at
/// <c>a76145af</c>): <see cref="ListNotes"/> answers <c>{count, total, truncated, items}</c>, <see cref="GetNote"/> one note, both inside
/// the library's untrusted frame. The state of a note is <see cref="StateOpen"/>, <see cref="StateDone"/> or <see cref="StateSteppedBack"/>.
/// </summary>
public static class AuditusNoteProtocol
{
    public const string ListNotes = "list_notes";
    public const string GetNote = "get_note";

    public const string StateArgument = "state";
    public const string OpenValue = "open";
    public const string KindArgument = "kind";
    public const string RequestValue = "request";
    public const string HasDeadlineArgument = "has_deadline";
    public const string MinImportanceArgument = "min_importance";
    public const string ReceivedSinceArgument = "received_since";
    public const string TakeArgument = "take";
    public const string IdArgument = "id";

    public const string ItemsKey = "items";
    public const string TruncatedKey = "truncated";
    public const string IdKey = "id";
    public const string StateKey = "state";
    public const string TopicKey = "topic";
    public const string SubjectKey = "subject";
    public const string ExpectedActionKey = "expectedAction";
    public const string DeadlineKey = "deadline";
    public const string ReceivedUtcKey = "receivedUtc";

    public const string StateOpen = "Open";
    public const string StateDone = "Done";
    public const string StateSteppedBack = "SteppedBack";
}
