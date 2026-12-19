// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Regista.Tests.Memory.Golden;

/// <summary>
/// The golden set: the owner sentences, the cross-language cases and the retrieval cases.
/// </summary>
internal sealed record MemoryGoldenSet(
    IReadOnlyList<MemoryGoldenEntry> Entries,
    IReadOnlyList<MemoryGoldenCrossLanguageCase> CrossLanguage,
    IReadOnlyList<MemoryGoldenRetrievalCase> Retrieval);
