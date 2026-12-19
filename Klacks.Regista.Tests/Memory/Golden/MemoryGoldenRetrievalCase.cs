// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Regista.Tests.Memory.Golden;

/// <summary>
/// A question of the owner and whether the keywords the pass writes for an earlier project or decision sentence should select that item.
/// </summary>
/// <param name="Id">Unique name of the case</param>
/// <param name="EntryId">The id of the anchored entry whose sentence was stored</param>
/// <param name="QuestionLanguage">The language code of the question (report only)</param>
/// <param name="Question">The owner's question, as speech</param>
/// <param name="ExpectSelected">True when the item should be selected by the question (a measurement, not a gate)</param>
internal sealed record MemoryGoldenRetrievalCase(string Id, string EntryId, string QuestionLanguage, string Question, bool ExpectSelected);
