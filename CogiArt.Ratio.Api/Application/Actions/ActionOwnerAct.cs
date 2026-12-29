// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Actions;

/// <summary>What the owner did about a waiting call. Stored as a number.</summary>
public enum ActionOwnerAct
{
    None = 0,
    Approved = 1,
    Declined = 2,
    Expired = 3,
}
