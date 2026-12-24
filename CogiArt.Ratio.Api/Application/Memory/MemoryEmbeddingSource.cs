// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Memory;

/// <summary>
/// An active memory item as the background job sees it: <paramref name="Text"/> and <paramref name="OriginQuote"/> are what gets
/// embedded; <paramref name="StoredModelId"/> and <paramref name="StoredTextHash"/> describe the stored vector, both null when
/// there is none.
/// </summary>
public sealed record MemoryEmbeddingSource(Guid ItemId, string Text, string OriginQuote, string? StoredModelId, string? StoredTextHash);
