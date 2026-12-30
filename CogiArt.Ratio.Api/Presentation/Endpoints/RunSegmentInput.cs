// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Presentation.Endpoints;

/// <summary>
/// One segment of the owner's request as the client sends it. The kind is read as text, so a missing or unknown kind never makes the
/// body invalid: it counts as pasted (<see cref="RunInputSegments"/>).
/// </summary>
/// <param name="Kind">"Speech", "Pasted" or "Heard"; anything else (also "Unclassified") counts as pasted</param>
/// <param name="Text">The segment's text</param>
public sealed record RunSegmentInput(string? Kind, string? Text);
