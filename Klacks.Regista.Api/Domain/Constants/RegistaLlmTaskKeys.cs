// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Regista.Api.Domain.Constants;

/// <summary>
/// The keys of Regista's model tasks: <see cref="Orchestration"/> (the assistant that plans and calls the tools of the connected apps)
/// and <see cref="Summary"/> (optional, a cheaper model for summaries).
/// </summary>
public static class RegistaLlmTaskKeys
{
    public const string Orchestration = "orchestration";
    public const string Summary = "summary";
}
