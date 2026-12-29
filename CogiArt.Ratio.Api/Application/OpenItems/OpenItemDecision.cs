// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.OpenItems;


/// <summary>The owner's click on a line. <see cref="Undo"/> follows a line again that was ended by a click or by time.</summary>
public enum OpenItemDecision
{
    Done,
    NotNeeded,
    Undo,
}
