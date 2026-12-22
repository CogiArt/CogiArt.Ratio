// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Presentation.Endpoints;

/// <summary>
/// The runs of the owner's current conversation.
/// </summary>
/// <param name="RunIds">Run ids, oldest first</param>
public sealed record CurrentRunsView(IReadOnlyList<Guid> RunIds);
