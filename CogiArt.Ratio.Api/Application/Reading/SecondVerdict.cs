// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Reading;

/// <summary>What the second question said about a candidate; only Clear is stored.</summary>
public enum SecondVerdict
{
    Unclear = 0,
    Subject = 1,
    Same = 2,
    Against = 3,
    Clear = 4,
}
