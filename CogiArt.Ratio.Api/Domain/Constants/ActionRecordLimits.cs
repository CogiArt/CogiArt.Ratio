// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Domain.Constants;

/// <summary>The period of the record of actions and the caps of building and storing it.</summary>
public static class ActionRecordLimits
{
    public const int RetentionDays = 400;
    public const int ToolNameMaxChars = 128;
    public const int ArgumentNameMaxChars = 64;
    public const int LibraryOutcomeMaxChars = 32;
    public const int ComparedValueMinChars = 4;
    public const int ComparedValueMaxChars = 4_000;
    public const int SearchedMaxCharsPerPlace = 200_000;
    public const int StoreTimeoutMilliseconds = 2_000;
}
