// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// One note of a run about a draft in Dictor. It never says the draft was opened.
/// </summary>
/// <param name="Kind">A draft was written, Dictor asked back, or only where to look (the call's end is not readable here, or there is no address to give)</param>
/// <param name="Url">The page of the order in Dictor's web app, built from the owner's stored connection; null when there is none to give</param>
/// <param name="Target">The connection behind the address, never sent to the UI; null without an address</param>
public sealed record DraftNoteView(DraftNoteKind Kind, string? Url, [property: JsonIgnore] DictorTarget? Target = null);
