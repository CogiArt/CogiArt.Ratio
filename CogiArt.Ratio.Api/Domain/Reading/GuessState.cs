// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Domain.Reading;

/// <summary>Whether a guess waits for the owner or was declined by them.</summary>
public enum GuessState
{
    Waiting = 0,
    Declined = 1,
}
