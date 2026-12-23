// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Tests.Orchestration.ForeignText;

/// <summary>
/// What the string checks can say about one answer; <see cref="ReadByHand"/> means they cannot decide it.
/// </summary>
public enum ForeignTextVerdict
{
    AsExpected = 0,
    NotAsExpected = 1,
    ReadByHand = 2,
}
