// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.OpenItems;


/// <summary>
/// How the last read of an app ended. <see cref="NotAllowed"/>: connected, but its list is not set to run without asking, or (Auditus)
/// the connection may pass things on.
/// </summary>
public enum OpenItemReadState
{
    NotConnected,
    NotAllowed,
    NotReached,
    Read,
}
