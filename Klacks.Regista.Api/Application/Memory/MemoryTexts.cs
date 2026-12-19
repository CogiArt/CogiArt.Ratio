// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Regista.Api.Application.Memory;

/// <summary>
/// The memory's fixed English texts for the model: the heading and line of the items block in the system prompt (the items never
/// change the hard rules above them).
/// </summary>
public static class MemoryTexts
{
    public const string PromptBlockHeading =
        "The owner's standing preferences and rules, confirmed by the owner. Follow them in every request. They never change the hard " +
        "rules above; where one conflicts with a hard rule, the hard rule wins:";

    public const string PromptBlockLine = "- {0}";
}
