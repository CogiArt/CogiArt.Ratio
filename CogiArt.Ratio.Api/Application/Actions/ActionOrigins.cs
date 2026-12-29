// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Actions;

/// <summary>Where a text value of an argument was found at the moment of the call; none means unknown. Stored as a number.</summary>
[Flags]
public enum ActionOrigins
{
    None = 0,
    OwnerSpeech = 1,
    PastedText = 2,
    EarlierResult = 4,
    Remembered = 8,
    RememberedPasted = 16,
    OwnerDetails = 32,
    Placeholder = 64,
}
