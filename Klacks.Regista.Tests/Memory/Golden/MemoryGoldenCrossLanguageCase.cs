// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Regista.Tests.Memory.Golden;

/// <summary>
/// A rule stated in one language and used in a run in another: the stored item, the run's message and the mark the answer must carry.
/// </summary>
/// <param name="Id">Unique name of the case</param>
/// <param name="ItemText">The stored item (English)</param>
/// <param name="RunLanguage">The language code of the run's message (report only)</param>
/// <param name="RunMessage">The owner's message in the run</param>
/// <param name="MustContain">What the answer must contain when the rule applied</param>
internal sealed record MemoryGoldenCrossLanguageCase(string Id, string ItemText, string RunLanguage, string RunMessage, string MustContain);
