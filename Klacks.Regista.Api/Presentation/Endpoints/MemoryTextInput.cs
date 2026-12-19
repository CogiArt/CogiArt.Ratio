// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Regista.Api.Presentation.Endpoints;

/// <summary>
/// The body of an item change: the owner's new text, stored exactly as written.
/// </summary>
public sealed record MemoryTextInput(string? Text);
