// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Domain.Constants;

/// <summary>The limits of the one model call that reads the pre-fill for «About me»: its time, its input and its output.</summary>
public static class AboutMeModelLimits
{
    public const int MaxInputChars = 12_000;
    public const int MaxOutputTokens = 600;
    public const double Temperature = 0;
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);
}
