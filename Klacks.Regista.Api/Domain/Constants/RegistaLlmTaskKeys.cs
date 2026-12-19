// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Regista.Api.Domain.Constants;

/// <summary>
/// The keys of Regista's model tasks: <see cref="Orchestration"/> (the assistant that plans and calls the tools of the connected apps),
/// <see cref="Summary"/> (optional, a cheaper model for summaries) and <see cref="MemoryPass"/> (the background pass that proposes
/// memory candidates from the owner's speech).
/// </summary>
public static class RegistaLlmTaskKeys
{
    public const string Orchestration = "orchestration";
    public const string Summary = "summary";
    public const string MemoryPass = "memory-pass";
}
