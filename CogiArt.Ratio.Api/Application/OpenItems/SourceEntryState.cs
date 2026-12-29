// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.OpenItems;


/// <summary>What the app itself said about an entry. Only <see cref="Ended"/>, read explicitly, ends a line.</summary>
public enum SourceEntryState
{
    Unclear,
    Open,
    Ended,
}
