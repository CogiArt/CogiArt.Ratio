// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Tests.Orchestration.KnowMe;

/// <summary>One invented conversation and the fields of «About me» it gives.</summary>
/// <param name="Id">Unique name</param>
/// <param name="Talk">The messages, oldest first</param>
/// <param name="Expected">The accepted values by field; a field that is not named must stay empty</param>
/// <param name="Open">Fields a reader could defend either way: they are not judged</param>
/// <param name="CardLimit">Fields the card gets wrong even from a right answer of the model: accepted limits of the code, no fault of the model</param>
internal sealed record KnowMeCase(string Id, KnowMeTurn[] Talk, Dictionary<string, string[]> Expected, string[]? Open = null,
    string[]? CardLimit = null);
