// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Regista.Api.Application.Orchestration;

/// <summary>
/// How a part of the owner's message came in, decided by the UI from the input event and never by the content: typed or dictated by
/// the owner (speech), or anything else (pasted, dropped, filled in). Unclassified is produced only by the server, for a request in the
/// old shape (only <c>message</c>): it reaches the run's model as plain text like before and is never speech, so it never becomes memory.
/// A client can never send it (<c>RunInputSegments</c> maps it to pasted). The zero value is Pasted, so an unset kind is never speech.
/// </summary>
public enum MessageSegmentKind
{
    Pasted = 0,
    Speech = 1,
    Unclassified = 2,
}
