// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>Where a conversation stands after the last fixed question of the getting to know.</summary>
public enum GettingToKnowState
{
    /// <summary>No fixed question was asked.</summary>
    None,

    /// <summary>The question may still be answered.</summary>
    UnderWay,

    /// <summary>Ratio said the closing words, or replied often enough without asking on.</summary>
    Ended,

    /// <summary>Ratio left the questions after something hard.</summary>
    Stopped,
}
