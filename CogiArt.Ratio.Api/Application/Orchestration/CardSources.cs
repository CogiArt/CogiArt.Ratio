// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// What a confirmation card names as the places its arguments may contain text from. It says what was read or pasted before the call
/// was asked for, not that any of it is in the arguments.
/// </summary>
/// <param name="Connections">The connections whose text the model was given, in the order first read</param>
/// <param name="PastedText">True when the owner pasted text in this conversation</param>
/// <param name="RememberedPastedText">True when an item remembered from pasted text was in the prompt of this conversation</param>
public sealed record CardSources(IReadOnlyList<ForeignSource> Connections, bool PastedText, bool RememberedPastedText);
