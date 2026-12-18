// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Regista.Api.Application.Orchestration;

/// <summary>
/// Who wrote a message of the conversation shown to the owner.
/// </summary>
public enum RunMessageRole
{
    Owner = 0,
    Assistant = 1,
}
