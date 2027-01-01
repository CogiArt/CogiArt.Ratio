// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.AboutMe;

/// <summary>A sentence that names a street with its house number, taken apart.</summary>
/// <param name="Street">Street and house number, the number in digits</param>
/// <param name="Place">What is left of the sentence, a postal code said in words in digits; empty when nothing is left</param>
/// <param name="Own">The sentence itself says that the speaker lives there</param>
internal sealed record AboutMeHomeAddress(string Street, string Place, bool Own);
