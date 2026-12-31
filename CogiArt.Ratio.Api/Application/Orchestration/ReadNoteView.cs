// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// One note of Auditus a run read, as the owner may open it. It carries nothing of the note but its address. Stored beside the notes
/// about drafts, so an older release still loads the conversation and leaves it out.
/// </summary>
/// <param name="Url">The page of the note in Auditus' web app, built from the owner's stored connection</param>
/// <param name="Target">The connection behind the address, never sent to the UI</param>
public sealed record ReadNoteView(string Url, [property: JsonIgnore] AppTarget? Target = null);
