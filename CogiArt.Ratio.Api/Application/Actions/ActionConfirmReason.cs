// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Actions;

/// <summary>Why a call waited for the owner's click. Stored as a number.</summary>
public enum ActionConfirmReason
{
    ToolPolicy = 0,
    ForeignContentOutward = 1,
}
