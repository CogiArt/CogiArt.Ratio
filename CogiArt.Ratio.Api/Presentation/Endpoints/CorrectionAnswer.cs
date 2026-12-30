// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Presentation.Endpoints;

/// <summary>What the owner said to the question whether a change of a draft holds from now on.</summary>
public enum CorrectionAnswer
{
    Remember = 0,
    ChangeRule = 1,
    OnlyThisTime = 2,
}
