// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;

namespace CogiArt.Ratio.Tests.Orchestration;

/// <summary>
/// The owner just chose a longer time: what is held still says <see cref="HeldDays"/>, a fresh question answers
/// <see cref="ChosenDays"/>. A deletion run that does not ask anew deletes too much.
/// </summary>
internal sealed class JustLengthenedRetention : IConversationRetention
{
    internal const int HeldDays = 5;
    internal const int ChosenDays = 365;

    public int? Days => HeldDays;

    public DateTime? ExpiredAtOrBefore(DateTime nowUtc) => nowUtc.AddDays(-HeldDays);

    public Task<DateTime?> ExpiredAtOrBeforeFreshAsync(DateTime nowUtc, CancellationToken cancellationToken) =>
        Task.FromResult<DateTime?>(nowUtc.AddDays(-ChosenDays));
}
