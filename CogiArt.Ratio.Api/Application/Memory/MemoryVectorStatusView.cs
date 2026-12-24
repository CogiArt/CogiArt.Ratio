// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Memory;

/// <summary>
/// What the owner's route tells about the meaning search: the state of the vector tables, whether an embedding model is there and
/// the version of the extension.
/// </summary>
public sealed record MemoryVectorStatusView(MemoryVectorState State, bool ModelAvailable, string? ExtensionVersion);
