// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Domain.Constants;

/// <summary>
/// The caps of the conversation a continued run carries: <see cref="MaxTokens"/> at most, never more than the run's token budget divided
/// by <see cref="RunBudgetShare"/>, and the newest exchange's tool results count at most as that cap divided by
/// <see cref="NewestToolResultsShare"/> when older exchanges are admitted.
/// </summary>
public static class HistoryLimits
{
    public const int MaxTokens = 12_000;
    public const int RunBudgetShare = 3;
    public const int NewestToolResultsShare = 3;
}
