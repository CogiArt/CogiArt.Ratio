// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Domain.OpenItems;

/// <summary>
/// Why a line is no longer followed. Stored as a number. <see cref="ReadDone"/>: the app itself said it is finished;
/// <see cref="DoneByOwner"/> and <see cref="NotNeeded"/>: the owner's click; <see cref="Expired"/>: nobody touched it, which says nothing about whether it is done.
/// </summary>
public enum OpenItemEnd
{
    ReadDone = 0,
    DoneByOwner = 1,
    NotNeeded = 2,
    Expired = 3,
}
