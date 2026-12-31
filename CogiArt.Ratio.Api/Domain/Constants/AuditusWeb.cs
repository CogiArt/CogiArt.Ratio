// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Domain.Constants;

/// <summary>
/// What Ratio needs of Auditus to show the owner one read note: the tool that reads one note (read from <c>CogiArt.Auditus</c>, its
/// answer holds the note's <see cref="NoteIdKey"/> inside the library's untrusted frame), the page of one note in its web app
/// (<c>/notes/{id}</c>, served from the origin of its MCP route) and how many notes of one run are offered.
/// </summary>
public static class AuditusWeb
{
    public const string NoteTool = "get_note";
    public const string NoteIdKey = "id";
    public const string NoteIdFormat = "D";
    public const string NotePath = "/notes/";
    public const int NoteLinksPerRun = 3;
}
