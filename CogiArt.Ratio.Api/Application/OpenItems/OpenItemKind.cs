// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.OpenItems;


/// <summary>What is open: a draft that waits for the release, a question of Dictor, or a message with something to do or a deadline.</summary>
public enum OpenItemKind
{
    DraftWaiting,
    QuestionWaiting,
    Message,
}
